namespace TrueAccess;

/// <summary>
/// How a Node's or Edge's existence and properties were established by the
/// Adaptive Ingestion Engine. Drives the suggested <see cref="ConfidenceLevel"/> —
/// see <see cref="TrustModel.SuggestedConfidence"/>.
/// </summary>
public enum IngestionMethod
{
    /// <summary>Pulled straight from the source system's own management API (AWS IAM, Active Directory).</summary>
    DirectApiIngestion,

    /// <summary>Inferred by mapping network topology or Kafka consumer-group membership.</summary>
    TopologyInference,

    /// <summary>No analysis performed yet — maximum exposure is assumed as a safe default (typical for custom web apps).</summary>
    AssumedMaxExposure,

    /// <summary>An AI agent parsed source or container code and proved the exact data/behavior.</summary>
    AgentSourceAnalysis
}
