namespace TrueAccess;

/// <summary>
/// Well-known resource (node) type identifiers. Like <see cref="EdgeTypes"/>,
/// this is a convenience list — GraphNode.ResourceType is a plain string so
/// new resource kinds (a new SaaS app, a new compute primitive) never require
/// a schema change.
/// </summary>
public static class ResourceTypes
{
    public const string User = "User";
    public const string Laptop = "Laptop";
    public const string MobileDevice = "MobileDevice";
    public const string ApiGateway = "ApiGateway";
    public const string LoadBalancer = "LoadBalancer";
    public const string Microservice = "Microservice";
    public const string KubernetesPod = "KubernetesPod";
    public const string Container = "Container";
    public const string KafkaTopic = "KafkaTopic";
    public const string S3Bucket = "S3Bucket";
    public const string Database = "Database";
    public const string File = "File";
    public const string JwtToken = "JwtToken";
    public const string SshKey = "SshKey";
    public const string ServiceAccount = "ServiceAccount";
    public const string SlackChannel = "SlackChannel";
    public const string CiCdPipeline = "CiCdPipeline";
    public const string NetworkSegment = "NetworkSegment";
    public const string StreamProcessor = "StreamProcessor";
    public const string Organization = "Organization";
    public const string SqlServerInstance = "SqlServerInstance";
    public const string Product = "Product";
    public const string SecurityGroup = "SecurityGroup";

    // --- SQL security layer (server logins, database-scoped roles) ---
    public const string SqlLogin = "SqlLogin";
    public const string SqlRole = "SqlRole";

    // --- API surface (fine-grained routes exposed by a microservice) ---
    public const string Endpoint = "Endpoint";

    // --- Basket/session tier ---
    public const string Cache = "Cache";
    public const string Session = "Session";

    // --- Order content ---
    public const string Order = "Order";

    // --- Physical access ---
    public const string Facility = "Facility";
    public const string BadgeCredential = "BadgeCredential";
}
