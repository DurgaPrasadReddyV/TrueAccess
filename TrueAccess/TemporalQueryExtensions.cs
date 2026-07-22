using Microsoft.EntityFrameworkCore;

namespace TrueAccess;

/// <summary>
/// Point-in-time ("time travel") query helpers over the bitemporal Nodes/Edges
/// tables — directly supports the "reconstruct the graph as of 02:14 AM" use
/// case from the vision doc.
/// </summary>
public static class TemporalQueryExtensions
{
    public static IQueryable<GraphNode> AsOf(this IQueryable<GraphNode> nodes, DateTimeOffset pointInTime) =>
        nodes.Where(n => n.ValidFrom <= pointInTime && (n.ValidTo == null || n.ValidTo > pointInTime));

    public static IQueryable<GraphEdge> AsOf(this IQueryable<GraphEdge> edges, DateTimeOffset pointInTime) =>
        edges.Where(e => e.ValidFrom <= pointInTime && (e.ValidTo == null || e.ValidTo > pointInTime));

    /// <summary>
    /// One-hop blast radius: every node reachable from <paramref name="nodeId"/>
    /// via an outgoing edge that was valid at <paramref name="pointInTime"/>.
    /// Recurse in application code (or a recursive SQL CTE) for multi-hop traversal.
    /// </summary>
    public static IQueryable<GraphNode> ReachableFrom(this TrueAccessDbContext db, Guid nodeId, DateTimeOffset pointInTime) =>
        db.Edges.AsOf(pointInTime)
            .Where(e => e.SourceNodeId == nodeId)
            .Select(e => e.TargetNode);
}
