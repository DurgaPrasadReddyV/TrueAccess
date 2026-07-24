using TrueAccess;

namespace TrueAccess.Seeding;

/// <summary>
/// Builds a compact but end-to-end mock company graph for "Contoso Retail" (and its
/// Wholesale Distribution arm): its systems of record (Workday, Active Directory,
/// OpenShift, a SQL Server fleet, a corporate badge/VPN system, and the custom
/// eShop-style storefront), the people, devices, and badges in them, the
/// storefront's microservice + API-endpoint architecture, a SQL Server permission
/// map spanning server logins and database-scoped roles, the content living in
/// those databases (products and orders) — and, the point of the exercise, who
/// has actually been touching which resources, and whether that lines up with
/// what the identity systems say they're allowed to touch.
///
/// Organized into numbered stages that match the checklist in README.md, so
/// later sessions can extend one stage at a time without re-reading all of
/// this back into context. Later stages depend on nodes created in earlier
/// ones (microservices before endpoints, endpoints before authorization
/// edges on them, etc.) — keep the stage order intact when editing.
/// </summary>
public static class GraphSeeder
{
    public static void Seed(TrueAccessDbContext db)
    {
        var now = DateTimeOffset.UtcNow;
        var t0 = now.AddDays(-14);              // initial ingestion sweep across every system
        var agentDoneCatalog = now.AddDays(-10); // AI agent finished parsing Catalog.API's source
        var agentDoneOrdering = now.AddDays(-6); // AI agent finished parsing Ordering.API's source
        var agentDoneIdentity = now.AddDays(-4); // AI agent finished parsing Identity.API's source
        var sqlSweep = now.AddDays(-3);          // direct ingestion sweep of SQL Server system catalogs (logins/roles)
        var endpointSweep = now.AddDays(-2);     // API gateway / OpenAPI-spec discovery sweep (route-level detail)
        var viewsStart = now.AddDays(-2);        // access-log correlation window (products)
        var ordersStart = now.AddDays(-1);       // access-log correlation window (orders)

        // ===================================================================
        // Stage 1 — Organization + Namespaces (the systems of record)
        // ===================================================================
        var orgRoot = NewNamespace("org_root", "Enterprise Root (CMDB)", "CMDB",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, 100);
        var workday = NewNamespace("workday_hr", "Workday", "HRIS",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, 90);
        var activeDirectory = NewNamespace("active_directory", "Corporate Active Directory", "IGA",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, 90);
        var openshift = NewNamespace("openshift_platform", "OpenShift Container Platform", "ContainerPlatform",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, 85);
        var sqlDiscovery = NewNamespace("sql_discovery", "SQL Server Fleet Discovery", "DatabaseDiscovery",
            ConfidenceLevel.Medium, IngestionMethod.TopologyInference, 60);
        var sqlSecurity = NewNamespace("sql_security", "SQL Server Security Catalog (sys.server_principals / sys.database_role_members)", "DatabasePermissions",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, 88);
        var customAppAnalysis = NewNamespace("custom_app_analysis", "Custom Web App / Microservice Code", "ApplicationSecurity",
            ConfidenceLevel.Low, IngestionMethod.AssumedMaxExposure, 25);
        var apiSpecDiscovery = NewNamespace("api_spec_discovery", "API Gateway Route Discovery", "ApiGateway",
            ConfidenceLevel.Medium, IngestionMethod.TopologyInference, 65);
        var accessAnalytics = NewNamespace("access_analytics", "Access & Usage Log Correlation", "Observability",
            ConfidenceLevel.Medium, IngestionMethod.TopologyInference, 60);
        var badgeVpn = NewNamespace("badge_vpn", "Corporate Badge & VPN Access System", "PhysicalAccessControl",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, 80);
        var eshopCustomers = NewNamespace("eshop_customers", "eShop Customer Identity Store (Identity.API)", "ApplicationIdentityStore",
            ConfidenceLevel.Medium, IngestionMethod.TopologyInference, 55);

        db.Namespaces.AddRange(orgRoot, workday, activeDirectory, openshift, sqlDiscovery, sqlSecurity,
            customAppAnalysis, apiSpecDiscovery, accessAnalytics, badgeVpn, eshopCustomers);

        var org = NewNode(orgRoot, "contoso-retail", ResourceTypes.Organization, NodeRole.Resource, "Contoso Retail",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0, trustScore: 100);
        db.Nodes.Add(org);

        // ===================================================================
        // Stage 2 — People & devices (Workday + Active Directory)
        //
        // Two business units share the same legal org and identity systems:
        // Contoso Retail (Merchandising / Engineering / Marketing / Support /
        // IT Operations / Finance, based at the Austin HQ) and Contoso
        // Wholesale Distribution (based at the Dallas Distribution Center).
        // ===================================================================
        var employees = new (string Id, string Name, string Dept, string Title, bool IsContractor, string Site)[]
        {
            ("E1001", "Priya Nair",     "Merchandising",          "Senior Merchandising Manager",     false, "AUS-HQ"),
            ("E1002", "Daniel Cho",     "Merchandising",          "Pricing Analyst",                   false, "AUS-HQ"),
            ("E1007", "Wei Zhang",      "Merchandising",          "Merchandising Coordinator",         false, "AUS-HQ"),
            ("E1003", "Alex Rivera",    "Engineering",            "Software Engineer — Catalog",       false, "AUS-HQ"),
            ("E1004", "Morgan Lee",     "Engineering",            "Software Engineer — Ordering",      false, "AUS-HQ"),
            ("E1008", "Taylor Brooks",  "Engineering",            "Software Engineer — Identity/Platform", false, "AUS-HQ"),
            ("E1009", "Priyanka Desai", "IT Operations",          "Database Administrator",            false, "AUS-HQ"),
            ("E1013", "Grace Kim",      "IT Operations",          "IT Support Specialist",             false, "AUS-HQ"),
            ("E1005", "Sam Okafor",     "Marketing",              "Marketing Specialist",              false, "AUS-HQ"),
            ("E1010", "Isabella Martins","Marketing",             "Marketing Manager",                 false, "AUS-HQ"),
            ("E1006", "Jordan Blake",   "Support",                "Customer Support (Contractor)",     true,  "REMOTE"),
            ("E1011", "Chen Wu",        "Support",                "Customer Support (Contractor)",     true,  "AUS-HQ"),
            ("E1012", "Omar Haddad",    "Finance",                "Finance Analyst",                   false, "AUS-HQ"),
            ("E1014", "Marcus Webb",    "Wholesale Distribution", "Wholesale Account Manager",         false, "DAL-DC"),
            ("E1015", "Nadia Petrov",   "Wholesale Distribution", "Wholesale Operations Engineer",     false, "DAL-DC"),
        };

        var adAccounts = new Dictionary<string, GraphNode>();
        var laptops = new Dictionary<string, GraphNode>();

        foreach (var e in employees)
        {
            var hr = NewNode(workday, e.Id, ResourceTypes.User, NodeRole.Principal, e.Name,
                ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0,
                properties: new() { ["Department"] = e.Dept, ["Title"] = e.Title, ["IsContractor"] = e.IsContractor, ["Site"] = e.Site });

            var ad = NewNode(activeDirectory, $@"CORP\{e.Id}", ResourceTypes.User, NodeRole.Principal, e.Name,
                ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0,
                properties: new() { ["UserPrincipalName"] = $"{e.Id}@contoso.com" });

            var laptop = NewNode(activeDirectory, $"ASSET-{e.Id}", ResourceTypes.Laptop, NodeRole.Resource,
                $"{e.Name}'s Laptop", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);

            adAccounts[e.Id] = ad;
            laptops[e.Id] = laptop;
            db.Nodes.AddRange(hr, ad, laptop);

            db.Edges.Add(NewEdge(activeDirectory, ad, hr, EdgeTypes.MapsTo, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
            db.Edges.Add(NewEdge(activeDirectory, ad, laptop, EdgeTypes.Owns, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        }

        // ===================================================================
        // Stage 3 — Security groups & memberships
        // ===================================================================
        var sgSensitiveData = NewNode(activeDirectory, "SG-Merchandising-SensitiveData", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Merchandising Sensitive Data", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgEngineering = NewNode(activeDirectory, "SG-Engineering", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Engineering", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgAllEmployees = NewNode(activeDirectory, "SG-AllEmployees", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: All Employees", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgItOpsPrivileged = NewNode(activeDirectory, "SG-ITOps-Privileged", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: IT Operations — Privileged", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgFinanceSensitiveData = NewNode(activeDirectory, "SG-Finance-SensitiveData", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Finance Sensitive Data", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgSupportCustomerPii = NewNode(activeDirectory, "SG-Support-CustomerPII", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Support — Customer PII Access", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgWholesale = NewNode(activeDirectory, "SG-Wholesale", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Wholesale Distribution", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        db.Nodes.AddRange(sgSensitiveData, sgEngineering, sgAllEmployees, sgItOpsPrivileged,
            sgFinanceSensitiveData, sgSupportCustomerPii, sgWholesale);

        void JoinGroup(string employeeId, GraphNode group) => db.Edges.Add(
            NewEdge(activeDirectory, adAccounts[employeeId], group, EdgeTypes.MemberOf, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));

        foreach (var e in employees) JoinGroup(e.Id, sgAllEmployees);
        JoinGroup("E1001", sgSensitiveData);
        JoinGroup("E1002", sgSensitiveData);
        JoinGroup("E1003", sgEngineering);
        JoinGroup("E1004", sgEngineering);
        JoinGroup("E1008", sgEngineering);
        JoinGroup("E1009", sgItOpsPrivileged);
        JoinGroup("E1013", sgItOpsPrivileged);
        JoinGroup("E1012", sgFinanceSensitiveData);
        JoinGroup("E1014", sgWholesale);
        JoinGroup("E1015", sgWholesale);
        // Segmentation slip: Marcus (Wholesale, Dallas) was added to SG-Engineering during a cross-functional
        // integration project and never removed. SG-Engineering carries real structural reach (see the
        // troubleshooting grant on CatalogDb below), so this leftover membership is a genuine finding, not
        // just an audit footnote — Program.cs's segmentation-check report traces exactly what it opens up.
        // Nadia (also Wholesale) never needed it: B2BPortal.API's own service account covers her access.
        JoinGroup("E1014", sgEngineering);
        // Note: E1006 and E1011 (both Support contractors) are deliberately NOT in SG-Merchandising-SensitiveData
        // or SG-Support-CustomerPII. Stage 12 gives each of them a verified access edge anyway — those two
        // mismatches (one against a product, one against an order) are the demo's core payload.

        // ===================================================================
        // Stage 4 — Core platform & data tier (OpenShift microservices + SQL
        // Server fleet), including Catalog.API's Low → Verified trust upgrade
        // ===================================================================
        var webApp = NewNode(openshift, "svc-eshop-webapp", ResourceTypes.ApiGateway, NodeRole.Resource,
            "eShop Storefront (BFF)", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var orderingApiV1 = NewNode(openshift, "svc-ordering-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Ordering.API", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneOrdering);
        var orderingApiV2 = NewNode(customAppAnalysis, "svc-ordering-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Ordering.API", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneOrdering,
            properties: new() { ["AgentFinding"] = "Confirmed order-write path and its call-out to Basket.API to clear the cart on checkout" });
        var identityApiV1 = NewNode(openshift, "svc-identity-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Identity.API", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0, validTo: agentDoneIdentity);
        var identityApiV2 = NewNode(customAppAnalysis, "svc-identity-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Identity.API", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneIdentity,
            properties: new() { ["AgentFinding"] = "Confirmed issued JWTs carry a role claim but no per-customer scope restriction — any valid token can call any customer's order-history endpoint" });
        db.Nodes.AddRange(webApp, orderingApiV1, orderingApiV2, identityApiV1, identityApiV2);

        // Catalog.API: the Adaptive Ingestion Engine's flagship example. It starts as an
        // unanalyzed custom app (Low confidence, opaque, max exposure assumed) and gets
        // superseded — not deleted — once an AI agent parses its source.
        var catalogApiV1 = NewNode(customAppAnalysis, "svc-catalog-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Catalog.API", ConfidenceLevel.Low, IngestionMethod.AssumedMaxExposure, t0, validTo: agentDoneCatalog, isOpaque: true);
        var catalogApiV2 = NewNode(customAppAnalysis, "svc-catalog-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Catalog.API", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneCatalog, isOpaque: false,
            properties: new() { ["AgentFinding"] = "GetProductById returns the full record, including cost/margin fields, for flagged SKUs" });
        db.Nodes.AddRange(catalogApiV1, catalogApiV2);

        foreach (var e in employees)
            db.Edges.Add(NewEdge(openshift, laptops[e.Id], webApp, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));

        // RoutedThrough edges are re-versioned in lockstep with each service's own trust upgrade,
        // same pattern as Catalog.API — see the "known simplification" note in README.md.
        db.Edges.Add(NewEdge(openshift, webApp, orderingApiV1, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneOrdering));
        db.Edges.Add(NewEdge(customAppAnalysis, webApp, orderingApiV2, EdgeTypes.RoutedThrough, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneOrdering));
        db.Edges.Add(NewEdge(openshift, webApp, identityApiV1, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneIdentity));
        db.Edges.Add(NewEdge(customAppAnalysis, webApp, identityApiV2, EdgeTypes.RoutedThrough, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneIdentity));
        db.Edges.Add(NewEdge(openshift, webApp, catalogApiV1, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneCatalog));
        db.Edges.Add(NewEdge(customAppAnalysis, webApp, catalogApiV2, EdgeTypes.RoutedThrough, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneCatalog));

        var sqlProd01 = NewNode(sqlDiscovery, "SQL-PROD-01", ResourceTypes.SqlServerInstance, NodeRole.Resource, "SQL-PROD-01 (Catalog)", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var sqlProd02 = NewNode(sqlDiscovery, "SQL-PROD-02", ResourceTypes.SqlServerInstance, NodeRole.Resource, "SQL-PROD-02 (Ordering/Identity)", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var sqlProd03 = NewNode(sqlDiscovery, "SQL-PROD-03", ResourceTypes.SqlServerInstance, NodeRole.Resource, "SQL-PROD-03 (Reporting Replica)", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var catalogDb = NewNode(sqlDiscovery, "CatalogDb", ResourceTypes.Database, NodeRole.Resource, "CatalogDb", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var orderingDb = NewNode(sqlDiscovery, "OrderingDb", ResourceTypes.Database, NodeRole.Resource, "OrderingDb", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var identityDb = NewNode(sqlDiscovery, "IdentityDb", ResourceTypes.Database, NodeRole.Resource, "IdentityDb", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var reportingDb = NewNode(sqlDiscovery, "MerchandisingReportingDb", ResourceTypes.Database, NodeRole.Resource,
            "MerchandisingReportingDb (read replica)", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0,
            properties: new() { ["Purpose"] = "Read replica of CatalogDb, stood up so analysts and Finance don't need direct prod OLTP access" });
        db.Nodes.AddRange(sqlProd01, sqlProd02, sqlProd03, catalogDb, orderingDb, identityDb, reportingDb);

        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd01, catalogDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd02, orderingDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd02, identityDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd03, reportingDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, catalogDb, reportingDb, EdgeTypes.ReplicatesTo, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));

        db.Edges.Add(NewEdge(sqlDiscovery, orderingApiV1, orderingDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneOrdering));
        db.Edges.Add(NewEdge(customAppAnalysis, orderingApiV2, orderingDb, EdgeTypes.CanAccess, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneOrdering,
            properties: new() { ["AgentFinding"] = "Confirmed writes touch Orders, OrderLines, and Buyer PII columns (shipping address, payment last-4)" }));
        db.Edges.Add(NewEdge(sqlDiscovery, identityApiV1, identityDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneIdentity));
        db.Edges.Add(NewEdge(customAppAnalysis, identityApiV2, identityDb, EdgeTypes.CanAccess, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneIdentity,
            properties: new() { ["AgentFinding"] = "Owns the full IdentityDb schema — user credentials, refresh tokens, and claims" }));
        // Catalog.API's access to CatalogDb gets the same trust upgrade as the service itself.
        db.Edges.Add(NewEdge(sqlDiscovery, catalogApiV1, catalogDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDoneCatalog));
        db.Edges.Add(NewEdge(customAppAnalysis, catalogApiV2, catalogDb, EdgeTypes.CanAccess, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDoneCatalog,
            properties: new() { ["AgentFinding"] = "Confirmed exact columns read per query, including cost/margin fields on flagged SKUs" }));

        // Retail Engineering's standing troubleshooting grant on CatalogDb, provisioned at the AD group
        // level rather than per-person. Reasonable for the Retail engineers actually in the group — and
        // exactly what makes Marcus's leftover SG-Engineering membership (Stage 3) a real finding rather
        // than a cosmetic one: it structurally reaches a Retail-only production database from Dallas.
        db.Edges.Add(NewEdge(activeDirectory, sgEngineering, catalogDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0,
            properties: new() { ["Note"] = "AD group policy: SG-Engineering has troubleshooting access to CatalogDb" }));

        // ===================================================================
        // Stage 5 — Extended microservices: Basket.API + Redis cache (Retail),
        // and B2BPortal.API (Wholesale Distribution, Dallas)
        // ===================================================================
        var basketApi = NewNode(openshift, "svc-basket-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Basket.API", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var basketCache = NewNode(openshift, "redis-basket-cache", ResourceTypes.Cache, NodeRole.Resource,
            "Redis — Basket/Session Cache", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var b2bPortalApi = NewNode(openshift, "svc-b2bportal-api", ResourceTypes.Microservice, NodeRole.Principal,
            "B2BPortal.API (Wholesale, Dallas)", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        db.Nodes.AddRange(basketApi, basketCache, b2bPortalApi);

        db.Edges.Add(NewEdge(openshift, webApp, basketApi, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        db.Edges.Add(NewEdge(openshift, basketApi, basketCache, EdgeTypes.CanAccess, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        // Wholesale buyers reach the ordering backend through their own portal, not the retail storefront.
        db.Edges.Add(NewEdge(openshift, laptops["E1014"], b2bPortalApi, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        db.Edges.Add(NewEdge(openshift, laptops["E1015"], b2bPortalApi, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, b2bPortalApi, orderingDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0,
            properties: new() { ["Note"] = "Read-only: wholesale orders share the OrderingDb schema with retail" }));

        // ===================================================================
        // Stage 6 — SQL security layer: server logins and database-scoped
        // roles, for both service accounts and a handful of humans with
        // direct (non-app-tier) database access. This is a second, higher-
        // fidelity source of truth for "who can reach which database" —
        // Program.cs cross-references it against the topology-inferred
        // CanAccess edges from Stage 4/5 to find where the two sources
        // agree (corroborated) and where only one of them sees the access
        // (a "shadow" or "phantom" access finding).
        // ===================================================================
        GraphNode SqlRole(string dbKey, GraphNode db_, string roleName)
        {
            var role = NewNode(sqlSecurity, $"{dbKey}_{roleName}", ResourceTypes.SqlRole, NodeRole.Policy,
                $"{dbKey}.{roleName}", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep,
                properties: new() { ["RoleName"] = roleName });
            db.Nodes.Add(role);
            db.Edges.Add(NewEdge(sqlSecurity, db_, role, EdgeTypes.Contains, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep));
            return role;
        }

        var catalogReader = SqlRole("CatalogDb", catalogDb, "db_datareader");
        var catalogOwner = SqlRole("CatalogDb", catalogDb, "db_owner");
        var orderingWriter = SqlRole("OrderingDb", orderingDb, "db_datawriter");
        var orderingReader = SqlRole("OrderingDb", orderingDb, "db_datareader");
        var orderingOwner = SqlRole("OrderingDb", orderingDb, "db_owner");
        var identityOwner = SqlRole("IdentityDb", identityDb, "db_owner");
        var reportingReader = SqlRole("MerchandisingReportingDb", reportingDb, "db_datareader");
        var reportingOwner = SqlRole("MerchandisingReportingDb", reportingDb, "db_owner");

        GraphNode SqlLogin(string loginId, GraphNode instance, string displayName, GraphNode mapsToPrincipal)
        {
            var login = NewNode(sqlSecurity, loginId, ResourceTypes.SqlLogin, NodeRole.Principal, displayName,
                ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep);
            db.Nodes.Add(login);
            db.Edges.Add(NewEdge(sqlSecurity, login, instance, EdgeTypes.CanAccess, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep));
            db.Edges.Add(NewEdge(sqlSecurity, login, mapsToPrincipal, EdgeTypes.MapsTo, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep));
            return login;
        }

        void Grant(GraphNode login, GraphNode role) => db.Edges.Add(
            NewEdge(sqlSecurity, login, role, EdgeTypes.MemberOf, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep));

        // Service-account logins — one per microservice that talks directly to SQL, scoped to the
        // narrowest role that service actually needs. Each of these corroborates a Stage 4/5 CanAccess edge.
        Grant(SqlLogin("SQLLOGIN-SVC-CatalogApi", sqlProd01, "svc-catalog-api (SQL login)", catalogApiV2), catalogReader);
        Grant(SqlLogin("SQLLOGIN-SVC-OrderingApi", sqlProd02, "svc-ordering-api (SQL login)", orderingApiV2), orderingWriter);
        Grant(SqlLogin("SQLLOGIN-SVC-IdentityApi", sqlProd02, "svc-identity-api (SQL login)", identityApiV2), identityOwner);
        Grant(SqlLogin("SQLLOGIN-SVC-B2BPortal", sqlProd02, "svc-b2bportal-api (SQL login)", b2bPortalApi), orderingReader);

        // Human direct-access logins — none of these has a corroborating app-tier CanAccess edge, because
        // topology inference only sees service-to-service traffic, not a person connecting with SSMS.
        // Each is a legitimate business reason to have standing prod access; Program.cs flags them for
        // review anyway, which is the point — "legitimate" and "worth periodically re-justifying" aren't
        // mutually exclusive.
        var priyankaLogin = SqlLogin("SQLLOGIN-E1009", sqlProd01, "Priyanka Desai (DBA, SQL login)", adAccounts["E1009"]);
        db.Edges.Add(NewEdge(sqlSecurity, priyankaLogin, sqlProd02, EdgeTypes.CanAccess, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep));
        db.Edges.Add(NewEdge(sqlSecurity, priyankaLogin, sqlProd03, EdgeTypes.CanAccess, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, sqlSweep));
        Grant(priyankaLogin, catalogOwner);
        Grant(priyankaLogin, orderingOwner);
        Grant(priyankaLogin, identityOwner);
        Grant(priyankaLogin, reportingOwner);

        var omarLogin = SqlLogin("SQLLOGIN-E1012", sqlProd03, "Omar Haddad (Finance, SQL login)", adAccounts["E1012"]);
        Grant(omarLogin, reportingReader); // sanctioned exception — this is exactly what the read replica exists for

        var alexLogin = SqlLogin("SQLLOGIN-E1003", sqlProd01, "Alex Rivera (Catalog engineer, SQL login)", adAccounts["E1003"]);
        Grant(alexLogin, catalogReader); // direct prod debugging access, off the app tier entirely

        // ===================================================================
        // Stage 7 — API endpoint layer: fine-grained routes exposed by each
        // microservice, discovered from the API gateway's route table /
        // OpenAPI specs. One endpoint (Catalog.API's admin cost report) is
        // restricted to a specific security group at the authorization
        // layer — a second, independent place the same kind of "who can
        // reach this vs. who's allowed to" mismatch can occur.
        // ===================================================================
        GraphNode Endpoint(GraphNode service, string method, string path, bool sensitive = false, string? note = null)
        {
            var ep = NewNode(apiSpecDiscovery, $"{service.ExternalId}::{method} {path}", ResourceTypes.Endpoint, NodeRole.Resource,
                $"{method} {path}", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, endpointSweep,
                properties: new() { ["Method"] = method, ["Path"] = path, ["IsSensitive"] = sensitive, ["Note"] = note });
            db.Nodes.Add(ep);
            db.Edges.Add(NewEdge(apiSpecDiscovery, service, ep, EdgeTypes.Exposes, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, endpointSweep));
            return ep;
        }

        Endpoint(catalogApiV2, "GET", "/api/catalog/items");
        Endpoint(catalogApiV2, "GET", "/api/catalog/items/{id}");
        var catalogAdminEndpoint = Endpoint(catalogApiV2, "GET", "/api/catalog/admin/cost-report", sensitive: true,
            note: "Returns supplier cost/margin fields across every SKU — meant for Merchandising only");
        Endpoint(orderingApiV2, "POST", "/api/orders");
        Endpoint(orderingApiV2, "GET", "/api/orders/{id}");
        Endpoint(identityApiV2, "POST", "/connect/token");
        Endpoint(basketApi, "GET", "/api/basket/{id}");
        Endpoint(basketApi, "POST", "/api/basket");
        Endpoint(b2bPortalApi, "GET", "/api/wholesale/orders");

        // Authorization policy on the sensitive endpoint, sourced from the app's own authz config —
        // same namespace/confidence as the rest of the endpoint layer, since it comes from the same sweep.
        db.Edges.Add(NewEdge(apiSpecDiscovery, sgSensitiveData, catalogAdminEndpoint, EdgeTypes.CanAccess, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, endpointSweep,
            properties: new() { ["Note"] = "Authorization policy: requires SG-Merchandising-SensitiveData" }));

        // ===================================================================
        // Stage 8 — Content: products living in CatalogDb
        // ===================================================================
        var products = new (string Sku, string Name, decimal Price, bool Sensitive, string? SensitiveReason)[]
        {
            ("SKU-1001", "Aurora Wireless Headphones",  129.99m, false, null),
            ("SKU-1002", "Contoso Trail Backpack",       79.99m, false, null),
            ("SKU-1003", "EcoFlow Solar Charger",        59.99m, false, null),
            ("SKU-1004", "Nimbus Running Shoes",        109.99m, false, null),
            ("SKU-1005", "Contoso Wholesale Pallet — Assorted Electronics", 4899.00m, false, null),
            ("SKU-2001", "NextGen Smart Thermostat (Unreleased Q1 Launch)", 199.99m, true, "Unreleased SKU — embargoed until Q1 launch"),
            ("SKU-2002", "Titan Server Rack Cooling Unit (Cost Sheet)",     899.00m, true, "Row includes supplier cost/margin fields"),
        };

        var productNodes = new Dictionary<string, GraphNode>();
        foreach (var p in products)
        {
            var confidence = p.Sensitive ? ConfidenceLevel.Verified : ConfidenceLevel.Medium;
            var method = p.Sensitive ? IngestionMethod.AgentSourceAnalysis : IngestionMethod.TopologyInference;
            var product = NewNode(sqlDiscovery, p.Sku, ResourceTypes.Product, NodeRole.Resource, p.Name, confidence, method, t0,
                properties: new() { ["Price"] = p.Price, ["IsSensitive"] = p.Sensitive, ["SensitiveReason"] = p.SensitiveReason });
            productNodes[p.Sku] = product;
            db.Nodes.Add(product);
            db.Edges.Add(NewEdge(sqlDiscovery, catalogDb, product, EdgeTypes.Contains, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        }

        // ===================================================================
        // Stage 9 — Order content: external customers and orders in
        // OrderingDb (distinct from corporate employees — these live in
        // Identity.API's own customer identity store, a separate, lower-
        // trust namespace than corporate AD).
        // ===================================================================
        var customers = new (string Id, string Name)[]
        {
            ("CUST-1001", "Jamie Fox"),
            ("CUST-1002", "Riley Chen"),
            ("CUST-1003", "Casey Morgan"),
        };
        var customerNodes = new Dictionary<string, GraphNode>();
        foreach (var c in customers)
        {
            var node = NewNode(eshopCustomers, c.Id, ResourceTypes.User, NodeRole.Principal, c.Name,
                ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
            customerNodes[c.Id] = node;
            db.Nodes.Add(node);
        }

        var orders = new (string Id, string CustomerId, decimal Total, string ShipState, string PaymentLast4, string[] Skus)[]
        {
            ("ORDER-9001", "CUST-1001", 259.98m, "TX", "4242", new[] { "SKU-1001", "SKU-1004" }),
            ("ORDER-9002", "CUST-1002", 79.99m,  "CA", "1881", new[] { "SKU-1002" }),
            ("ORDER-9003", "CUST-1003", 59.99m,  "NY", "0099", new[] { "SKU-1003" }),
        };
        var orderNodes = new Dictionary<string, GraphNode>();
        foreach (var o in orders)
        {
            var order = NewNode(sqlDiscovery, o.Id, ResourceTypes.Order, NodeRole.Resource, o.Id,
                ConfidenceLevel.Medium, IngestionMethod.TopologyInference, ordersStart,
                properties: new() { ["OrderTotal"] = o.Total, ["ShippingState"] = o.ShipState, ["PaymentLast4"] = o.PaymentLast4, ["ContainsPii"] = true });
            orderNodes[o.Id] = order;
            db.Nodes.Add(order);
            db.Edges.Add(NewEdge(sqlDiscovery, orderingDb, order, EdgeTypes.Contains, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, ordersStart));
            db.Edges.Add(NewEdge(sqlDiscovery, customerNodes[o.CustomerId], order, EdgeTypes.Placed, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, ordersStart));
            foreach (var sku in o.Skus)
                db.Edges.Add(NewEdge(sqlDiscovery, order, productNodes[sku], EdgeTypes.Contains, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, ordersStart));
        }

        // ===================================================================
        // Stage 10 — Basket/session tier: an active Redis-backed cart for
        // one customer, linking the customer identity to the cache.
        // ===================================================================
        var session1 = NewNode(accessAnalytics, "SESSION-CUST-1001", ResourceTypes.Session, NodeRole.Resource,
            "Active basket — Jamie Fox", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, ordersStart,
            properties: new() { ["BasketSkus"] = "SKU-1003,SKU-1004", ["CartTotal"] = 169.98m });
        db.Nodes.Add(session1);
        db.Edges.Add(NewEdge(openshift, basketCache, session1, EdgeTypes.Contains, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, ordersStart));
        db.Edges.Add(NewEdge(accessAnalytics, customerNodes["CUST-1001"], session1, EdgeTypes.AuthenticatesAs, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, ordersStart));

        // ===================================================================
        // Stage 11 — Physical access: facilities and badges. Jordan Blake
        // (fully remote contractor) deliberately has no badge record at
        // all — normal for a remote worker, and the contrast point for the
        // "standing privileged access nobody's physically exercised in
        // months" finding on Priyanka's Data Center badge below.
        // ===================================================================
        var facAustinHq = NewNode(badgeVpn, "SITE-AUS-HQ", ResourceTypes.Facility, NodeRole.Resource,
            "Contoso HQ — Austin, TX", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var facAustinDc = NewNode(badgeVpn, "SITE-AUS-DATACENTER", ResourceTypes.Facility, NodeRole.Resource,
            "Data Center — Austin HQ (restricted)", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0,
            properties: new() { ["Restricted"] = true });
        var facDallasDc = NewNode(badgeVpn, "SITE-DAL-DC", ResourceTypes.Facility, NodeRole.Resource,
            "Contoso Distribution Center — Dallas, TX", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        db.Nodes.AddRange(facAustinHq, facAustinDc, facDallasDc);
        db.Edges.Add(NewEdge(badgeVpn, facAustinHq, facAustinDc, EdgeTypes.Contains, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));

        var badges = new Dictionary<string, GraphNode>(); // employeeId -> badge (E1006 deliberately absent)

        GraphNode? Badge(string employeeId)
        {
            if (employeeId == "E1006") return null; // remote contractor — no corporate badge was ever issued
            var badge = NewNode(badgeVpn, $"BADGE-{employeeId}", ResourceTypes.BadgeCredential, NodeRole.Resource,
                $"{employees.First(e => e.Id == employeeId).Name}'s Badge", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
            db.Nodes.Add(badge);
            db.Edges.Add(NewEdge(badgeVpn, adAccounts[employeeId], badge, EdgeTypes.Owns, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
            badges[employeeId] = badge;
            return badge;
        }

        void BadgeAccess(GraphNode? badge, GraphNode facility, DateTimeOffset lastSwipeAt)
        {
            if (badge is null) return;
            db.Edges.Add(NewEdge(badgeVpn, badge, facility, EdgeTypes.BadgeAccessTo, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0,
                properties: new() { ["LastSwipeAt"] = lastSwipeAt.ToString("O") }));
        }

        foreach (var e in employees)
        {
            var badge = Badge(e.Id);
            var homeFacility = e.Site switch { "DAL-DC" => facDallasDc, "REMOTE" => null, _ => facAustinHq };
            if (homeFacility is not null) BadgeAccess(badge, homeFacility, now.AddDays(-1));
        }

        // Data Center access is restricted to IT Operations. Priyanka holds standing db_owner on every
        // database (Stage 6) but her badge shows she hasn't physically swiped into the Data Center in
        // over three months — her access is entirely remote/VPN now. Grace still swipes in regularly.
        BadgeAccess(badges["E1009"], facAustinDc, now.AddDays(-97));
        BadgeAccess(badges["E1013"], facAustinDc, now.AddDays(-2));

        // ===================================================================
        // Stage 12 — Content movement (who is actually viewing/touching
        // what): products and orders both.
        // ===================================================================
        void RecordProductView(string employeeId, string sku, ConfidenceLevel confidence, IngestionMethod method, DateTimeOffset viewedAt, string note) =>
            db.Edges.Add(NewEdge(accessAnalytics, adAccounts[employeeId], productNodes[sku], EdgeTypes.Views, confidence, method, viewedAt,
                properties: new() { ["Note"] = note }));

        void RecordOrderView(string employeeId, string orderId, ConfidenceLevel confidence, IngestionMethod method, DateTimeOffset viewedAt, string note) =>
            db.Edges.Add(NewEdge(accessAnalytics, adAccounts[employeeId], orderNodes[orderId], EdgeTypes.Views, confidence, method, viewedAt,
                properties: new() { ["Note"] = note }));

        // Legitimate, expected sensitive-product access.
        RecordProductView("E1001", "SKU-2001", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, viewsStart.AddHours(3),
            "Merchandising Manager reviewing unreleased launch pricing — expected");
        RecordProductView("E1002", "SKU-2002", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, viewsStart.AddHours(4),
            "Pricing Analyst reviewing supplier cost sheet — expected");

        // Anomalous: a support contractor, not a member of SG-Merchandising-SensitiveData, viewed an embargoed SKU.
        RecordProductView("E1006", "SKU-2001", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, viewsStart.AddHours(6),
            "Support contractor — NOT a member of SG-Merchandising-SensitiveData — viewed an embargoed SKU");

        // Ordinary public-catalog browsing, only inferred from general traffic logs (lower confidence, by design).
        RecordProductView("E1003", "SKU-1001", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(1), "Routine catalog browsing");
        RecordProductView("E1004", "SKU-1004", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(1), "Routine catalog browsing");
        RecordProductView("E1005", "SKU-1002", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(2), "Marketing content research");
        RecordProductView("E1005", "SKU-1003", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(2), "Marketing content research");
        RecordProductView("E1014", "SKU-1005", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(5), "Wholesale account manager checking pallet stock");

        // Legitimate order access: the Ordering engineer investigating a specific bug ticket.
        RecordOrderView("E1004", "ORDER-9002", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, ordersStart.AddHours(1),
            "Ordering engineer debugging a reported checkout issue — ticket-linked");

        // Anomalous, parallel to the SKU-2001 finding but one layer over: a second Support contractor,
        // not a member of SG-Support-CustomerPII (nobody currently is), viewed a customer order carrying
        // PII (shipping address, payment last-4) with no support-ticket correlation found.
        RecordOrderView("E1011", "ORDER-9001", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, ordersStart.AddHours(2),
            "Support contractor — NOT a member of SG-Support-CustomerPII — viewed a customer order containing PII, no linked ticket found");

        db.SaveChanges();
    }

    // ------------------------------------------------------------------
    // Helpers — keep the stages above declarative instead of repeating
    // object-initializer boilerplate for every node/edge.
    // ------------------------------------------------------------------

    private static NamespaceAuthority NewNamespace(string key, string displayName, string sourceSystemType,
        ConfidenceLevel defaultConfidence, IngestionMethod defaultMethod, int trustScore) => new()
    {
        Id = Guid.NewGuid(),
        Key = key,
        DisplayName = displayName,
        SourceSystemType = sourceSystemType,
        DefaultConfidenceLevel = defaultConfidence,
        DefaultIngestionMethod = defaultMethod,
        TrustScore = trustScore,
        CreatedAt = DateTimeOffset.UtcNow
    };

    private static GraphNode NewNode(NamespaceAuthority ns, string externalId, string resourceType, NodeRole role,
        string displayName, ConfidenceLevel confidence, IngestionMethod method, DateTimeOffset validFrom,
        DateTimeOffset? validTo = null, int? trustScore = null, bool isOpaque = false,
        Dictionary<string, object?>? properties = null) => new()
    {
        Id = Guid.NewGuid(),
        Namespace = ns,
        NamespaceId = ns.Id,
        ExternalId = externalId,
        ResourceType = resourceType,
        Role = role,
        DisplayName = displayName,
        ConfidenceLevel = confidence,
        IngestionMethod = method,
        TrustScore = trustScore ?? TrustModel.SuggestedScore(confidence),
        IsOpaque = isOpaque,
        ValidFrom = validFrom,
        ValidTo = validTo,
        IngestedAt = validFrom,
        Properties = properties ?? new()
    };

    private static GraphEdge NewEdge(NamespaceAuthority ns, GraphNode source, GraphNode target, string edgeType,
        ConfidenceLevel confidence, IngestionMethod method, DateTimeOffset validFrom, DateTimeOffset? validTo = null,
        Dictionary<string, object?>? properties = null) => new()
    {
        Id = Guid.NewGuid(),
        Namespace = ns,
        NamespaceId = ns.Id,
        SourceNode = source,
        SourceNodeId = source.Id,
        TargetNode = target,
        TargetNodeId = target.Id,
        EdgeType = edgeType,
        ConfidenceLevel = confidence,
        IngestionMethod = method,
        ValidFrom = validFrom,
        ValidTo = validTo,
        IngestedAt = validFrom,
        Properties = properties ?? new()
    };
}
