namespace TrueAccess;

/// <summary>
/// Well-known edge type identifiers. This is a convenience list, not an
/// exhaustive enum: the UAG schema is deliberately schema-on-read, so an
/// ingestion pipeline for a brand-new source system can introduce a new
/// edge type string without a database migration or a code change here.
/// </summary>
public static class EdgeTypes
{
    public const string CanAccess = "CAN_ACCESS";
    public const string CanAssume = "CAN_ASSUME";
    public const string RoutedThrough = "ROUTED_THROUGH";
    public const string ProducesTo = "PRODUCES_TO";
    public const string ConsumesFrom = "CONSUMES_FROM";
    public const string Owns = "OWNS";
    public const string MemberOf = "MEMBER_OF";
    public const string AuthenticatesAs = "AUTHENTICATES_AS";
    public const string NetworkRouteTo = "NETWORK_ROUTE_TO";
    public const string BadgeAccessTo = "BADGE_ACCESS_TO";
    public const string ConnectedTo = "CONNECTED_TO";
    public const string Contains = "CONTAINS";
    public const string Hosts = "HOSTS";
    public const string Views = "VIEWS";
    public const string MapsTo = "MAPS_TO";
}
