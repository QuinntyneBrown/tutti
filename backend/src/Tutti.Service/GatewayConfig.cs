using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tutti.Service;

/// <summary>
/// Configuration for the local HTTPS gateway (<c>gateway/gateway.json</c>, L2-058 AC6-AC7) supervised by
/// <c>Tutti.Tray</c> on Windows. When absent, the tray runs the node alone on <c>http://localhost:&lt;port&gt;</c>.
/// </summary>
public sealed record GatewayConfig(
    [property: JsonPropertyName("nodePath")] string NodePath,
    [property: JsonPropertyName("scriptPath")] string ScriptPath,
    [property: JsonPropertyName("publicHostname")] string PublicHostname,
    [property: JsonPropertyName("upstreamHost")] string UpstreamHost,
    [property: JsonPropertyName("apiUrl")] string ApiUrl,
    [property: JsonPropertyName("bindAddress")] string BindAddress,
    [property: JsonPropertyName("httpsPort")] int HttpsPort,
    [property: JsonPropertyName("httpPort")] int HttpPort,
    [property: JsonPropertyName("tlsCert")] string TlsCert,
    [property: JsonPropertyName("tlsKey")] string TlsKey,
    [property: JsonPropertyName("logFile")] string? LogFile = null)
{
    public const string FileName = "gateway.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public string PublicUrl =>
        HttpsPort == 443 ? $"https://{PublicHostname}" : $"https://{PublicHostname}:{HttpsPort}";

    public IReadOnlyDictionary<string, string> ToEnvironment() => new Dictionary<string, string>
    {
        ["TUTTI_PUBLIC_HOSTNAME"] = PublicHostname,
        ["TUTTI_UPSTREAM_HOST"] = UpstreamHost,
        ["TUTTI_API_URL"] = ApiUrl,
        ["TUTTI_GATEWAY_BIND"] = string.IsNullOrWhiteSpace(BindAddress) ? "127.0.0.1" : BindAddress,
        ["TUTTI_HTTPS_PORT"] = HttpsPort.ToString(),
        ["TUTTI_HTTP_PORT"] = HttpPort.ToString(),
        ["TUTTI_TLS_CERT"] = TlsCert,
        ["TUTTI_TLS_KEY"] = TlsKey,
    };

    /// <summary>Reads <paramref name="path"/> if present and complete; returns null otherwise.</summary>
    public static GatewayConfig? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var config = JsonSerializer.Deserialize<GatewayConfig>(File.ReadAllText(path), JsonOptions);
            if (config is null || !config.IsValid()) return null;
            return config;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private bool IsValid() =>
        !string.IsNullOrWhiteSpace(NodePath)
        && !string.IsNullOrWhiteSpace(ScriptPath)
        && !string.IsNullOrWhiteSpace(PublicHostname)
        && !string.IsNullOrWhiteSpace(UpstreamHost)
        && !string.IsNullOrWhiteSpace(ApiUrl)
        && !string.IsNullOrWhiteSpace(TlsCert)
        && !string.IsNullOrWhiteSpace(TlsKey)
        && HttpsPort is > 0 and < 65536
        && HttpPort is > 0 and < 65536;
}
