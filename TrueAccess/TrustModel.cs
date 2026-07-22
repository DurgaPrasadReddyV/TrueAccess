namespace TrueAccess;

/// <summary>
/// Maps the qualitative Confidence-Based Trust Model onto a 0-100 TrustScore
/// so the ingestion pipeline has one consistent baseline to start from. A
/// Node or Namespace can still be assigned a different score once more
/// signal is available (age of last verification, number of corroborating
/// sources, known false-positive history...) — these are just defaults.
/// </summary>
public static class TrustModel
{
    public static int SuggestedScore(ConfidenceLevel level) => level switch
    {
        ConfidenceLevel.Low => 25,
        ConfidenceLevel.Medium => 60,
        ConfidenceLevel.High => 85,
        ConfidenceLevel.Verified => 100,
        _ => 0
    };

    public static ConfidenceLevel SuggestedConfidence(IngestionMethod method) => method switch
    {
        IngestionMethod.DirectApiIngestion => ConfidenceLevel.High,
        IngestionMethod.TopologyInference => ConfidenceLevel.Medium,
        IngestionMethod.AssumedMaxExposure => ConfidenceLevel.Low,
        IngestionMethod.AgentSourceAnalysis => ConfidenceLevel.Verified,
        _ => ConfidenceLevel.Low
    };
}
