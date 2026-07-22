using TrueAccess;

namespace TrueAccess.Seeding;

/// <summary>
/// Builds a compact but end-to-end mock company graph for "Contoso Retail":
/// its systems of record (Workday, Active Directory, OpenShift, a SQL Server
/// fleet, and the custom eShop-style storefront), the people and devices in
/// them, the storefront's microservice architecture, the products living in
/// its databases, and — the point of the exercise — who has actually been
/// viewing which products.
///
/// Organized into numbered stages that match the checklist in README.md, so
/// later sessions can extend one stage at a time without re-reading all of
/// this back into context.
/// </summary>
public static class GraphSeeder
{
    public static void Seed(TrueAccessDbContext db)
    {
        var now = DateTimeOffset.UtcNow;
        var t0 = now.AddDays(-14);        // initial ingestion sweep across every system
        var agentDone = now.AddDays(-3);  // AI agent finished parsing Catalog.API's source
        var viewsStart = now.AddDays(-2); // access-log correlation window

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
        var customAppAnalysis = NewNamespace("custom_app_analysis", "Custom Web App / Microservice Code", "ApplicationSecurity",
            ConfidenceLevel.Low, IngestionMethod.AssumedMaxExposure, 25);
        var accessAnalytics = NewNamespace("access_analytics", "Access & Usage Log Correlation", "Observability",
            ConfidenceLevel.Medium, IngestionMethod.TopologyInference, 60);

        db.Namespaces.AddRange(orgRoot, workday, activeDirectory, openshift, sqlDiscovery, customAppAnalysis, accessAnalytics);

        var org = NewNode(orgRoot, "contoso-retail", ResourceTypes.Organization, NodeRole.Resource, "Contoso Retail",
            ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0, trustScore: 100);
        db.Nodes.Add(org);

        // ===================================================================
        // Stage 2 — People & devices (Workday + Active Directory)
        // ===================================================================
        var employees = new (string Id, string Name, string Dept, string Title, bool IsContractor)[]
        {
            ("E1001", "Priya Nair",   "Merchandising", "Senior Merchandising Manager",  false),
            ("E1002", "Daniel Cho",   "Merchandising", "Pricing Analyst",                false),
            ("E1003", "Alex Rivera",  "Engineering",   "Software Engineer — Catalog",    false),
            ("E1004", "Morgan Lee",   "Engineering",   "Software Engineer — Ordering",   false),
            ("E1005", "Sam Okafor",   "Marketing",     "Marketing Specialist",           false),
            ("E1006", "Jordan Blake", "Support",       "Customer Support (Contractor)",  true),
        };

        var adAccounts = new Dictionary<string, GraphNode>();
        var laptops = new Dictionary<string, GraphNode>();

        foreach (var e in employees)
        {
            var hr = NewNode(workday, e.Id, ResourceTypes.User, NodeRole.Principal, e.Name,
                ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0,
                properties: new() { ["Department"] = e.Dept, ["Title"] = e.Title, ["IsContractor"] = e.IsContractor });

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

        var sgSensitiveData = NewNode(activeDirectory, "SG-Merchandising-SensitiveData", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Merchandising Sensitive Data", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgEngineering = NewNode(activeDirectory, "SG-Engineering", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: Engineering", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var sgAllEmployees = NewNode(activeDirectory, "SG-AllEmployees", ResourceTypes.SecurityGroup,
            NodeRole.Policy, "SG: All Employees", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        db.Nodes.AddRange(sgSensitiveData, sgEngineering, sgAllEmployees);

        void JoinGroup(string employeeId, GraphNode group) => db.Edges.Add(
            NewEdge(activeDirectory, adAccounts[employeeId], group, EdgeTypes.MemberOf, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));

        foreach (var e in employees) JoinGroup(e.Id, sgAllEmployees);
        JoinGroup("E1001", sgSensitiveData);
        JoinGroup("E1002", sgSensitiveData);
        JoinGroup("E1003", sgEngineering);
        JoinGroup("E1004", sgEngineering);
        // Note: E1006 (Jordan Blake, contractor) is deliberately NOT in SG-Merchandising-SensitiveData.
        // Stage 5 gives them a verified VIEWS edge to a sensitive product anyway — that mismatch is the demo's payload.

        // ===================================================================
        // Stage 3 — Platform & data tier (OpenShift microservices + SQL Server fleet)
        // ===================================================================
        var webApp = NewNode(openshift, "svc-eshop-webapp", ResourceTypes.ApiGateway, NodeRole.Resource,
            "eShop Storefront (BFF)", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        var orderingApi = NewNode(openshift, "svc-ordering-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Ordering.API", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var identityApi = NewNode(openshift, "svc-identity-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Identity.API", ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0);
        db.Nodes.AddRange(webApp, orderingApi, identityApi);

        // Catalog.API: the Adaptive Ingestion Engine's flagship example. It starts as an
        // unanalyzed custom app (Low confidence, opaque, max exposure assumed) and gets
        // superseded — not deleted — once an AI agent parses its source three "days" later.
        var catalogApiV1 = NewNode(customAppAnalysis, "svc-catalog-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Catalog.API", ConfidenceLevel.Low, IngestionMethod.AssumedMaxExposure, t0, validTo: agentDone, isOpaque: true);
        var catalogApiV2 = NewNode(customAppAnalysis, "svc-catalog-api", ResourceTypes.Microservice, NodeRole.Principal,
            "Catalog.API", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDone, isOpaque: false,
            properties: new() { ["AgentFinding"] = "GetProductById returns the full record, including cost/margin fields, for flagged SKUs" });
        db.Nodes.AddRange(catalogApiV1, catalogApiV2);

        foreach (var e in employees)
            db.Edges.Add(NewEdge(openshift, laptops[e.Id], webApp, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));

        db.Edges.Add(NewEdge(openshift, webApp, orderingApi, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        db.Edges.Add(NewEdge(openshift, webApp, identityApi, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        db.Edges.Add(NewEdge(openshift, webApp, catalogApiV1, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDone));
        db.Edges.Add(NewEdge(openshift, webApp, catalogApiV2, EdgeTypes.RoutedThrough, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, agentDone));

        var sqlProd01 = NewNode(sqlDiscovery, "SQL-PROD-01", ResourceTypes.SqlServerInstance, NodeRole.Resource, "SQL-PROD-01", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var sqlProd02 = NewNode(sqlDiscovery, "SQL-PROD-02", ResourceTypes.SqlServerInstance, NodeRole.Resource, "SQL-PROD-02", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var catalogDb = NewNode(sqlDiscovery, "CatalogDb", ResourceTypes.Database, NodeRole.Resource, "CatalogDb", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var orderingDb = NewNode(sqlDiscovery, "OrderingDb", ResourceTypes.Database, NodeRole.Resource, "OrderingDb", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        var identityDb = NewNode(sqlDiscovery, "IdentityDb", ResourceTypes.Database, NodeRole.Resource, "IdentityDb", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0);
        db.Nodes.AddRange(sqlProd01, sqlProd02, catalogDb, orderingDb, identityDb);

        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd01, catalogDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd02, orderingDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, sqlProd02, identityDb, EdgeTypes.Hosts, ConfidenceLevel.High, IngestionMethod.DirectApiIngestion, t0));

        db.Edges.Add(NewEdge(sqlDiscovery, orderingApi, orderingDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        db.Edges.Add(NewEdge(sqlDiscovery, identityApi, identityDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0));
        // Catalog.API's access to CatalogDb gets the same trust upgrade as the service itself.
        db.Edges.Add(NewEdge(sqlDiscovery, catalogApiV1, catalogDb, EdgeTypes.CanAccess, ConfidenceLevel.Medium, IngestionMethod.TopologyInference, t0, validTo: agentDone));
        db.Edges.Add(NewEdge(customAppAnalysis, catalogApiV2, catalogDb, EdgeTypes.CanAccess, ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, agentDone,
            properties: new() { ["AgentFinding"] = "Confirmed exact columns read per query, including cost/margin fields on flagged SKUs" }));

        // ===================================================================
        // Stage 4 — Content (products living in CatalogDb)
        // ===================================================================
        var products = new (string Sku, string Name, decimal Price, bool Sensitive, string? SensitiveReason)[]
        {
            ("SKU-1001", "Aurora Wireless Headphones",  129.99m, false, null),
            ("SKU-1002", "Contoso Trail Backpack",       79.99m, false, null),
            ("SKU-1003", "EcoFlow Solar Charger",        59.99m, false, null),
            ("SKU-1004", "Nimbus Running Shoes",        109.99m, false, null),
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
        // Stage 5 — Content movement (who is actually viewing what)
        // ===================================================================
        void RecordView(string employeeId, string sku, ConfidenceLevel confidence, IngestionMethod method, DateTimeOffset viewedAt, string note) =>
            db.Edges.Add(NewEdge(accessAnalytics, adAccounts[employeeId], productNodes[sku], EdgeTypes.Views, confidence, method, viewedAt,
                properties: new() { ["Note"] = note }));

        // Legitimate, expected sensitive-data access.
        RecordView("E1001", "SKU-2001", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, viewsStart.AddHours(3),
            "Merchandising Manager reviewing unreleased launch pricing — expected");
        RecordView("E1002", "SKU-2002", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, viewsStart.AddHours(4),
            "Pricing Analyst reviewing supplier cost sheet — expected");

        // Anomalous: a support contractor, not a member of SG-Merchandising-SensitiveData, viewed an embargoed SKU.
        RecordView("E1006", "SKU-2001", ConfidenceLevel.Verified, IngestionMethod.AgentSourceAnalysis, viewsStart.AddHours(6),
            "Support contractor — NOT a member of SG-Merchandising-SensitiveData — viewed an embargoed SKU");

        // Ordinary public-catalog browsing, only inferred from general traffic logs (lower confidence, by design).
        RecordView("E1003", "SKU-1001", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(1), "Routine catalog browsing");
        RecordView("E1004", "SKU-1004", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(1), "Routine catalog browsing");
        RecordView("E1005", "SKU-1002", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(2), "Marketing content research");
        RecordView("E1005", "SKU-1003", ConfidenceLevel.Medium, IngestionMethod.TopologyInference, viewsStart.AddHours(2), "Marketing content research");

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
