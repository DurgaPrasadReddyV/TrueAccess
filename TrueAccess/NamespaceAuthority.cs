using System.ComponentModel.DataAnnotations;

namespace TrueAccess;

/// <summary>
/// An authoritative source system that owns a set of Nodes and/or Edges
/// (e.g. Key = "aws_us_east", "okta_corp", "kafka_prod"). Every Node and
/// Edge belongs to exactly one Namespace so lineage can always be traced
/// back to the system that asserted it.
/// </summary>
public class NamespaceAuthority
{
    public Guid Id { get; set; }

    /// <summary>Stable machine key, e.g. "aws_us_east", "okta_corp".</summary>
    [Required, MaxLength(200)]
    public string Key { get; set; } = default!;

    [Required, MaxLength(200)]
    public string DisplayName { get; set; } = default!;

    /// <summary>
    /// Category of the source system, e.g. "CSPM", "IGA", "EDR", "MDM",
    /// "HRIS", "MessagingFabric". Free text by design — new categories of
    /// tooling shouldn't require a migration.
    /// </summary>
    [MaxLength(100)]
    public string? SourceSystemType { get; set; }

    public string? Description { get; set; }

    /// <summary>0-100 baseline trust for this system as a whole; new Nodes/Edges from it default to this unless overridden individually.</summary>
    public int TrustScore { get; set; }

    /// <summary>Default confidence tier for resources ingested from this system, e.g. High for AWS IAM, Low for an unanalyzed custom app.</summary>
    public ConfidenceLevel DefaultConfidenceLevel { get; set; }

    public IngestionMethod DefaultIngestionMethod { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<GraphNode> Nodes { get; set; } = new List<GraphNode>();
    public ICollection<GraphEdge> Edges { get; set; } = new List<GraphEdge>();
}
