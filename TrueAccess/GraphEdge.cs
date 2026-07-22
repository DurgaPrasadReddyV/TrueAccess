using System.ComponentModel.DataAnnotations;

namespace TrueAccess;

/// <summary>
/// A directed relationship between two Nodes (an IAM grant, a network route,
/// a JWT scope, a data flow, a badge swipe...). Edges are never physically
/// deleted when access is revoked — ValidTo is capped instead — so the
/// graph remains a complete, append-only ledger of enterprise topology and
/// point-in-time ("time travel") queries stay correct.
/// </summary>
public class GraphEdge
{
    public Guid Id { get; set; }

    public Guid NamespaceId { get; set; }
    public NamespaceAuthority Namespace { get; set; } = default!;

    public Guid SourceNodeId { get; set; }
    public GraphNode SourceNode { get; set; } = default!;

    public Guid TargetNodeId { get; set; }
    public GraphNode TargetNode { get; set; } = default!;

    /// <summary>e.g. "CAN_ACCESS", "PRODUCES_TO" — see <see cref="EdgeTypes"/> for well-known values.</summary>
    [Required, MaxLength(100)]
    public string EdgeType { get; set; } = default!;

    /// <summary>Schema-on-read metadata payload specific to this relationship (e.g. IAM policy JSON, JWT scope list).</summary>
    public Dictionary<string, object?> Properties { get; set; } = new();

    /// <summary>e.g. Medium for a transit edge inferred from network/Kafka topology, High for a direct IAM grant.</summary>
    public ConfidenceLevel ConfidenceLevel { get; set; }

    /// <summary>How the ingestion engine established this edge.</summary>
    public IngestionMethod IngestionMethod { get; set; }

    // --- Bitemporal validity window (business/valid time) ---
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset? ValidTo { get; set; }

    // --- Transaction time: when the UAG itself learned/recorded this state ---
    public DateTimeOffset IngestedAt { get; set; } = DateTimeOffset.UtcNow;

    public bool IsCurrentlyValid => ValidTo is null || ValidTo > DateTimeOffset.UtcNow;
}
