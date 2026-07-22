namespace TrueAccess;

/// <summary>
/// How much the UAG trusts that a Node's or Edge's asserted state reflects
/// reality — the tiering described by the Adaptive Ingestion Engine's
/// Confidence-Based Trust Model. Deliberately ordered so callers can compare
/// tiers numerically (e.g. "has this node reached at least High confidence?").
/// </summary>
public enum ConfidenceLevel
{
    /// <summary>Default-deny-violation stance: maximum exposure assumed until disproven, e.g. an unanalyzed custom web app.</summary>
    Low = 0,

    /// <summary>Derived indirectly, e.g. network topology mapping or Kafka consumer-group inference.</summary>
    Medium = 1,

    /// <summary>Ingested directly from an authoritative source system's own API, e.g. AWS IAM or Active Directory.</summary>
    High = 2,

    /// <summary>Proven by direct evidence, e.g. an AI agent parsing source/container code to confirm exact behavior.</summary>
    Verified = 3
}
