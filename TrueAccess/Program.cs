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

Console.WriteLine("=== Contoso Retail — Universal Access Graph (demo seed) ===");
Console.WriteLine($"Namespaces : {namespaces.Count}");
Console.WriteLine($"Nodes      : {nodes.Count} ({nodes.Count(n => n.IsCurrentlyValid)} currently valid)");
Console.WriteLine($"Edges      : {edges.Count} ({edges.Count(e => e.IsCurrentlyValid)} currently valid)");
Console.WriteLine();

Console.WriteLine("=== Who is viewing the sensitive products? ===");
var sensitiveSgId = nodes.Single(n => n.ExternalId == "SG-Merchandising-SensitiveData").Id;
var authorizedViewerIds = edges
    .Where(e => e.EdgeType == EdgeTypes.MemberOf && e.TargetNodeId == sensitiveSgId)
    .Select(e => e.SourceNodeId)
    .ToHashSet();

var sensitiveViews = edges
    .Where(e => e.EdgeType == EdgeTypes.Views)
    .Select(e => new { Edge = e, Product = nodesById[e.TargetNodeId], Viewer = nodesById[e.SourceNodeId] })
    .Where(x => IsSensitiveProduct(x.Product))
    .OrderBy(x => x.Edge.ValidFrom);

foreach (var v in sensitiveViews)
{
    var flag = authorizedViewerIds.Contains(v.Viewer.Id)
        ? "authorized (in SG-Merchandising-SensitiveData)"
        : "*** NOT in SG-Merchandising-SensitiveData ***";
    Console.WriteLine($"- {v.Viewer.DisplayName} viewed \"{v.Product.DisplayName}\"");
    Console.WriteLine($"    confidence: {v.Edge.ConfidenceLevel} ({v.Edge.IngestionMethod}) — {flag}");
}
Console.WriteLine();

Console.WriteLine("=== Adaptive trust in action: Catalog.API ===");
var catalogApiVersions = nodes.Where(n => n.ExternalId == "svc-catalog-api").OrderBy(n => n.ValidFrom);
foreach (var v in catalogApiVersions)
{
    var status = v.IsCurrentlyValid ? "current" : "superseded";
    var to = v.ValidTo?.ToString("u") ?? "now";
    Console.WriteLine($"- [{status}] {v.ValidFrom:u} -> {to}: {v.ConfidenceLevel} via {v.IngestionMethod}, TrustScore={v.TrustScore}, Opaque={v.IsOpaque}");
}
Console.WriteLine();

Console.WriteLine("=== Blast radius: if Jordan Blake's laptop is compromised (4 hops) ===");
var jordanLaptopId = nodes.Single(n => n.ExternalId == "ASSET-E1006").Id;
foreach (var reached in ReachableFrom(jordanLaptopId, 4))
    Console.WriteLine($"- {reached.ResourceType,-16} {reached.DisplayName}");

// ---- local helpers ----

bool IsSensitiveProduct(GraphNode product)
{
    if (!product.Properties.TryGetValue("IsSensitive", out var value) || value is null) return false;
    return value switch
    {
        bool b => b,
        // Every Properties value comes back as JsonElement after a DB round trip
        // (System.Text.Json's default behavior for a Dictionary<string, object?>).
        JsonElement je => je.ValueKind == JsonValueKind.True,
        _ => false
    };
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
