using System.ComponentModel.DataAnnotations;

namespace TrueAccess;

/// <summary>
/// A generic resource node (a user, a laptop, an S3 bucket, a JWT token, a
/// Kafka topic...). Behavior is driven by ResourceType + Properties rather
/// than a rigid subtype hierarchy, so a brand-new resource kind never
/// requires a schema migration — only a new ingestion mapping.
/// </summary>
public class GraphNode
{
    public Guid Id { get; set; }

    public Guid NamespaceId { get; set; }
    public NamespaceAuthority Namespace { get; set; } = default!;

    /// <summary>This resource's identifier within its source system (an AWS ARN, an Okta user id, a device serial...).</summary>
    [Required, MaxLength(500)]
    public string ExternalId { get; set; } = default!;

    /// <summary>e.g. "User", "Laptop", "S3Bucket", "JwtToken" — see <see cref="ResourceTypes"/> for well-known values.</summary>
    [Required, MaxLength(100)]
    public string ResourceType { get; set; } = default!;

    [MaxLength(400)]
    public string? DisplayName { get; set; }

    /// <summary>Principal (acts), Resource (is acted upon), or Policy (governs/scopes access, e.g. a JWT).</summary>
    public NodeRole Role { get; set; }

    /// <summary>Schema-on-read metadata payload specific to this resource and source system.</summary>
    public Dictionary<string, object?> Properties { get; set; } = new();

    // --- Confidence-Based Trust Model ---

    /// <summary>0-100. Defaults to <see cref="TrustModel.SuggestedScore"/> for <see cref="ConfidenceLevel"/>, but can be overridden with additional signal.</summary>
    public int TrustScore { get; set; }

    public ConfidenceLevel ConfidenceLevel { get; set; }

    /// <summary>How the ingestion engine established this node's existence/properties.</summary>
    public IngestionMethod IngestionMethod { get; set; }

    /// <summary>
    /// True while this resource's real behavior is unobserved (e.g. a custom
    /// web app before an AI agent has parsed its source) and maximum
    /// exposure is being assumed defensively. Flips false once an agent
    /// analysis raises <see cref="IngestionMethod"/> to AgentSourceAnalysis.
    /// </summary>
    public bool IsOpaque { get; set; }

    // --- Bitemporal validity window (business/valid time) ---
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset? ValidTo { get; set; }

    // --- Transaction time: when the UAG itself learned/recorded this state ---
    public DateTimeOffset IngestedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<GraphEdge> OutgoingEdges { get; set; } = new List<GraphEdge>();
    public ICollection<GraphEdge> IncomingEdges { get; set; } = new List<GraphEdge>();

    public bool IsCurrentlyValid => ValidTo is null || ValidTo > DateTimeOffset.UtcNow;
}
