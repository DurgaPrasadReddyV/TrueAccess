namespace TrueAccess;

/// <summary>
/// Coarse classification of what a Node *does* in an access relationship,
/// independent of its concrete <see cref="GraphNode.ResourceType"/>. Bounded
/// to three values (unlike ResourceType), so this stays an enum: a user or a
/// microservice acts (Principal), a bucket or device is acted upon (Resource),
/// and a JWT or IAM policy governs/scopes the access (Policy).
/// </summary>
public enum NodeRole
{
    Principal,
    Resource,
    Policy
}
