using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrueAccess;
using TrueAccess.Seeding;

var options = new DbContextOptionsBuilder<TrueAccessDbContext>()
    .UseInMemoryDatabase("contoso-retail-uag")
    .Options;

using var db = new TrueAccessDbContext(options);
GraphSeeder.Seed(db);

// Pull everything into memory once so the reporting below is plain LINQ-to-objects —
// simplest and safest way to query a Dictionary<string,object?> property that went
// through the JSON value converter (see the README note on JsonElement round-tripping).
var namespaces = db.Namespaces.ToList();
var nodes = db.Nodes.ToList();
var edges = db.Edges.ToList();
var nodesById = nodes.ToDictionary(n => n.Id);

Console.WriteLine("=== Contoso Retail & Wholesale Distribution — Universal Access Graph (demo seed) ===");
Console.WriteLine($"Namespaces : {namespaces.Count}");
Console.WriteLine($"Nodes      : {nodes.Count} ({nodes.Count(n => n.IsCurrentlyValid)} currently valid)");
Console.WriteLine($"Edges      : {edges.Count} ({edges.Count(e => e.IsCurrentlyValid)} currently valid)");
Console.WriteLine();

// ===========================================================================
// Report 1 — Who is viewing the sensitive products?
// ===========================================================================
Console.WriteLine("=== Who is viewing the sensitive products? ===");
ReportGatedResourceViews(
    requiredGroupExternalId: "SG-Merchandising-SensitiveData",
    resourceFilter: n => n.ResourceType == ResourceTypes.Product && GetBool(n.Properties, "IsSensitive"));
Console.WriteLine();

// ===========================================================================
// Report 2 — Who is viewing PII-bearing customer orders? (same pattern, one layer over)
// ===========================================================================
Console.WriteLine("=== Who is viewing PII-bearing customer orders? ===");
ReportGatedResourceViews(
    requiredGroupExternalId: "SG-Support-CustomerPII",
    resourceFilter: n => n.ResourceType == ResourceTypes.Order && GetBool(n.Properties, "ContainsPii"));
Console.WriteLine();

// ===========================================================================
// Report 3 — Adaptive trust in action: every service that started opaque/
// topology-inferred and got upgraded once an agent read its source.
// ===========================================================================
Console.WriteLine("=== Adaptive trust in action: Catalog.API, Ordering.API, Identity.API ===");
foreach (var serviceId in new[] { "svc-catalog-api", "svc-ordering-api", "svc-identity-api" })
{
    Console.WriteLine($"-- {serviceId} --");
    foreach (var v in nodes.Where(n => n.ExternalId == serviceId).OrderBy(n => n.ValidFrom))
    {
        var status = v.IsCurrentlyValid ? "current" : "superseded";
        var to = v.ValidTo?.ToString("u") ?? "now";
        Console.WriteLine($"   [{status}] {v.ValidFrom:u} -> {to}: {v.ConfidenceLevel} via {v.IngestionMethod}, TrustScore={v.TrustScore}, Opaque={v.IsOpaque}");
        var finding = GetString(v.Properties, "AgentFinding");
        if (finding is not null) Console.WriteLine($"       AgentFinding: {finding}");
    }
}
Console.WriteLine();

// ===========================================================================
// Report 4 — SQL Server permission map: every server login and the
// database-scoped role(s) it actually holds, grouped by database.
// ===========================================================================
Console.WriteLine("=== SQL Server permission map (server logins -> database roles) ===");
var roleOwnership = edges
    .Where(e => e.EdgeType == EdgeTypes.Contains && nodesById[e.TargetNodeId].ResourceType == ResourceTypes.SqlRole)
    .GroupBy(e => nodesById[e.SourceNodeId], e => nodesById[e.TargetNodeId]);

foreach (var dbGroup in roleOwnership)
{
    Console.WriteLine($"-- {dbGroup.Key.DisplayName} --");
    foreach (var role in dbGroup)
    {
        var roleName = GetString(role.Properties, "RoleName") ?? role.DisplayName;
        var members = edges
            .Where(e => e.EdgeType == EdgeTypes.MemberOf && e.TargetNodeId == role.Id)
            .Select(e => nodesById[e.SourceNodeId]);

        foreach (var login in members)
        {
            var principal = edges.FirstOrDefault(e => e.EdgeType == EdgeTypes.MapsTo && e.SourceNodeId == login.Id) is { } mapsTo
                ? nodesById[mapsTo.TargetNodeId] : null;
            var kind = principal?.ResourceType == ResourceTypes.Microservice ? "service account" : "human";
            var reviewFlag = roleName == "db_owner" && kind == "human" ? "  *** human with db_owner — review ***" : "";
            Console.WriteLine($"   {roleName,-16} {principal?.DisplayName ?? login.DisplayName} ({kind}){reviewFlag}");
        }
    }
}
Console.WriteLine();

// ===========================================================================
// Report 5 — Corroboration check: does the topology-inferred CanAccess edge
// for each database agree with what SQL Server's own permission catalog
// says? Where only one source sees the access, that's worth a human look.
// ===========================================================================
Console.WriteLine("=== Corroboration check: network topology vs. SQL Server's own permission catalog ===");
foreach (var database in nodes.Where(n => n.ResourceType == ResourceTypes.Database))
{
    var topologyPrincipalIds = edges
        .Where(e => e.EdgeType == EdgeTypes.CanAccess && e.TargetNodeId == database.Id && e.IsCurrentlyValid
                 && nodesById[e.SourceNodeId].Role == NodeRole.Principal)
        .Select(e => e.SourceNodeId)
        .ToHashSet();

    var sqlCatalogPrincipalIds = edges
        .Where(e => e.EdgeType == EdgeTypes.Contains && e.SourceNodeId == database.Id && nodesById[e.TargetNodeId].ResourceType == ResourceTypes.SqlRole)
        .SelectMany(roleEdge => edges.Where(e => e.EdgeType == EdgeTypes.MemberOf && e.TargetNodeId == roleEdge.TargetNodeId))
        .Select(loginEdge => edges.FirstOrDefault(e => e.EdgeType == EdgeTypes.MapsTo && e.SourceNodeId == loginEdge.SourceNodeId)?.TargetNodeId)
        .Where(id => id.HasValue)
        .Select(id => id!.Value)
        .ToHashSet();

    var corroborated = topologyPrincipalIds.Intersect(sqlCatalogPrincipalIds).ToList();
    var sqlOnly = sqlCatalogPrincipalIds.Except(topologyPrincipalIds).ToList();
    var topologyOnly = topologyPrincipalIds.Except(sqlCatalogPrincipalIds).ToList();
    if (corroborated.Count == 0 && sqlOnly.Count == 0 && topologyOnly.Count == 0) continue;

    Console.WriteLine($"-- {database.DisplayName} --");
    foreach (var id in corroborated) Console.WriteLine($"   corroborated (both sources agree): {nodesById[id].DisplayName}");
    foreach (var id in sqlOnly) Console.WriteLine($"   *** SQL-catalog only — no network path found: {nodesById[id].DisplayName} (direct/human access — review) ***");
    foreach (var id in topologyOnly) Console.WriteLine($"   *** topology only — no SQL login found: {nodesById[id].DisplayName} (possible blind spot in the SQL sweep) ***");
}
Console.WriteLine();

// ===========================================================================
// Report 6 — Standing privileged access, rarely exercised physically:
// cross-reference db_owner grants against how recently that person's badge
// has actually swiped into a facility.
// ===========================================================================
Console.WriteLine("=== Standing db_owner access vs. restricted-area (Data Center) badge activity ===");
var dbOwnerRoles = nodes.Where(n => n.ResourceType == ResourceTypes.SqlRole && GetString(n.Properties, "RoleName") == "db_owner");
foreach (var role in dbOwnerRoles)
{
    var database = edges.Where(e => e.EdgeType == EdgeTypes.Contains && e.TargetNodeId == role.Id).Select(e => nodesById[e.SourceNodeId]).FirstOrDefault();
    var loginIds = edges.Where(e => e.EdgeType == EdgeTypes.MemberOf && e.TargetNodeId == role.Id).Select(e => e.SourceNodeId);

    foreach (var loginId in loginIds)
    {
        var mapsTo = edges.FirstOrDefault(e => e.EdgeType == EdgeTypes.MapsTo && e.SourceNodeId == loginId);
        if (mapsTo is null) continue;
        var principal = nodesById[mapsTo.TargetNodeId];
        if (principal.ResourceType != ResourceTypes.User) continue; // service accounts don't badge into buildings

        var badge = edges
            .Where(e => e.EdgeType == EdgeTypes.Owns && e.SourceNodeId == principal.Id && nodesById[e.TargetNodeId].ResourceType == ResourceTypes.BadgeCredential)
            .Select(e => nodesById[e.TargetNodeId])
            .FirstOrDefault();

        // Scoped to restricted-facility (Data Center) swipes specifically — a routine badge-in at the
        // general office would otherwise mask genuinely stale access to the room the servers sit in.
        var swipeTimes = badge is null ? new List<DateTimeOffset>() : edges
            .Where(e => e.EdgeType == EdgeTypes.BadgeAccessTo && e.SourceNodeId == badge.Id && GetBool(nodesById[e.TargetNodeId].Properties, "Restricted"))
            .Select(e => GetDateTimeOffset(e.Properties, "LastSwipeAt"))
            .Where(d => d.HasValue)
            .Select(d => d!.Value)
            .ToList();
        DateTimeOffset? lastSwipe = swipeTimes.Count > 0 ? swipeTimes.Max() : null;

        var flag = lastSwipe is null
            ? "no restricted-area (Data Center) badge access on record — this access is fully remote/VPN"
            : (DateTimeOffset.UtcNow - lastSwipe.Value).TotalDays switch
            {
                > 30 => $"*** {(int)(DateTimeOffset.UtcNow - lastSwipe.Value).TotalDays} days since last Data Center badge swipe — review standing access ***",
                var days => $"badged into the Data Center {(int)days} day(s) ago — recently active on-site"
            };
        Console.WriteLine($"- {principal.DisplayName} holds db_owner on {database?.DisplayName} — {flag}");
    }
}
Console.WriteLine();

// ===========================================================================
// Report 7 — Segmentation check: can anyone in Wholesale Distribution
// (Dallas) structurally reach Retail-only systems?
// ===========================================================================
Console.WriteLine("=== Segmentation check: Wholesale Distribution reaching Retail-only systems ===");
var retailOnlyExternalIds = new HashSet<string> { "CatalogDb", "MerchandisingReportingDb" };
foreach (var employeeId in new[] { "E1014", "E1015" })
{
    var adAccount = nodes.Single(n => n.ExternalId == $@"CORP\{employeeId}");
    var reachable = ReachableFrom(adAccount.Id, 4);
    var retailHits = reachable.Where(n => retailOnlyExternalIds.Contains(n.ExternalId)).ToList();
    if (retailHits.Count > 0)
        Console.WriteLine($"- *** {adAccount.DisplayName} (Wholesale Distribution, Dallas) structurally reaches: {string.Join(", ", retailHits.Select(n => n.DisplayName))} ***");
    else
        Console.WriteLine($"- {adAccount.DisplayName} (Wholesale Distribution, Dallas) — no structural reach into Retail-only systems (expected)");
}
Console.WriteLine();

// ===========================================================================
// Report 8 — Blast radius: if a laptop is compromised, what does an
// attacker reach in N hops? Contrast a remote contractor against the DBA.
// ===========================================================================
Console.WriteLine("=== Blast radius: if Jordan Blake's laptop is compromised (4 hops) ===");
var jordanLaptopId = nodes.Single(n => n.ExternalId == "ASSET-E1006").Id;
foreach (var reached in ReachableFrom(jordanLaptopId, 4))
    Console.WriteLine($"- {reached.ResourceType,-16} {reached.DisplayName}");
Console.WriteLine();

// ===========================================================================
// Report 9 — Reverse blast radius: walk backward from a resource to find
// everything that can structurally reach it, instead of forward from an
// endpoint. Same traversal machinery, opposite direction.
// ===========================================================================
Console.WriteLine("=== Reverse blast radius: who/what can structurally reach OrderingDb? (5 hops) ===");
var orderingDbId = nodes.Single(n => n.ExternalId == "OrderingDb").Id;
foreach (var reacher in ReachableTo(orderingDbId, 5))
    Console.WriteLine($"- {reacher.ResourceType,-16} {reacher.DisplayName}");

// ---- local helpers ----

bool GetBool(Dictionary<string, object?> properties, string key)
{
    if (!properties.TryGetValue(key, out var value) || value is null) return false;
    return value switch
    {
        bool b => b,
        // Every Properties value comes back as JsonElement after a DB round trip
        // (System.Text.Json's default behavior for a Dictionary<string, object?>).
        JsonElement je => je.ValueKind == JsonValueKind.True,
        _ => false
    };
}

string? GetString(Dictionary<string, object?> properties, string key)
{
    if (!properties.TryGetValue(key, out var value) || value is null) return null;
    return value switch
    {
        string s => s,
        JsonElement je when je.ValueKind == JsonValueKind.String => je.GetString(),
        _ => value.ToString()
    };
}

DateTimeOffset? GetDateTimeOffset(Dictionary<string, object?> properties, string key)
{
    var raw = GetString(properties, key);
    return raw is not null && DateTimeOffset.TryParse(raw, out var parsed) ? parsed : null;
}

void ReportGatedResourceViews(string requiredGroupExternalId, Func<GraphNode, bool> resourceFilter)
{
    var requiredGroupId = nodes.Single(n => n.ExternalId == requiredGroupExternalId).Id;
    var authorizedViewerIds = edges
        .Where(e => e.EdgeType == EdgeTypes.MemberOf && e.TargetNodeId == requiredGroupId)
        .Select(e => e.SourceNodeId)
        .ToHashSet();

    var gatedViews = edges
        .Where(e => e.EdgeType == EdgeTypes.Views)
        .Select(e => new { Edge = e, Resource = nodesById[e.TargetNodeId], Viewer = nodesById[e.SourceNodeId] })
        .Where(x => resourceFilter(x.Resource))
        .OrderBy(x => x.Edge.ValidFrom);

    foreach (var v in gatedViews)
    {
        var flag = authorizedViewerIds.Contains(v.Viewer.Id)
            ? $"authorized (in {requiredGroupExternalId})"
            : $"*** NOT in {requiredGroupExternalId} ***";
        Console.WriteLine($"- {v.Viewer.DisplayName} viewed \"{v.Resource.DisplayName}\"");
        Console.WriteLine($"    confidence: {v.Edge.ConfidenceLevel} ({v.Edge.IngestionMethod}) — {flag}");
    }
}

List<GraphNode> ReachableFrom(Guid startId, int maxHops)
{
    var visited = new HashSet<Guid> { startId };
    var frontier = new List<Guid> { startId };
    for (var hop = 0; hop < maxHops; hop++)
    {
        var next = new List<Guid>();
        foreach (var id in frontier)
        {
            foreach (var e in edges.Where(e => e.SourceNodeId == id && e.IsCurrentlyValid))
            {
                if (visited.Add(e.TargetNodeId)) next.Add(e.TargetNodeId);
            }
        }
        frontier = next;
    }
    visited.Remove(startId);
    return visited.Select(id => nodesById[id]).ToList();
}

List<GraphNode> ReachableTo(Guid startId, int maxHops)
{
    var visited = new HashSet<Guid> { startId };
    var frontier = new List<Guid> { startId };
    for (var hop = 0; hop < maxHops; hop++)
    {
        var next = new List<Guid>();
        foreach (var id in frontier)
        {
            foreach (var e in edges.Where(e => e.TargetNodeId == id && e.IsCurrentlyValid))
            {
                if (visited.Add(e.SourceNodeId)) next.Add(e.SourceNodeId);
            }
        }
        frontier = next;
    }
    visited.Remove(startId);
    return visited.Select(id => nodesById[id]).ToList();
}
