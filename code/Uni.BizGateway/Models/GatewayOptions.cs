namespace Uni.BizGateway.Models
{
    public class GatewayOptions
    {
        public Dictionary<string, AuthProfile> AuthProfiles { get; set; } = new();
        public Dictionary<string, TargetDefinition> BizTalkTargets { get; set; } = new();
        public Dictionary<string, TargetDefinition> ExternalTargets { get; set; } = new();
        public Dictionary<string, InboundRoute> InboundRoutes { get; set; } = new();
        public Dictionary<string, OutboundRoute> OutboundRoutes { get; set; } = new();
    }

    public class AuthProfile
    {
        public string Type { get; set; } = string.Empty;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? Authority { get; set; }
        public string? Audience { get; set; }
        public string? Header { get; set; }
        public string? Value { get; set; }
    }

    public class TargetDefinition
    {
        public string Address { get; set; } = string.Empty;
        public string? AuthProfile { get; set; }
        public string? Pipeline { get; set; }
    }

    public class InboundRoute
    {
        public string Path { get; set; } = string.Empty;
        public string? AuthProfile { get; set; }
        public string Target { get; set; } = string.Empty;
        public string Method { get; set; } = "POST";
    }

    public class OutboundRoute
    {
        public string Path { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public string Method { get; set; } = "POST";
    }
}
