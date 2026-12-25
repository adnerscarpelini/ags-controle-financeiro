using Microsoft.Extensions.Configuration;

namespace Ags.Finance.Web.Mcp;

/// <summary>Configurações de rede, segurança e limites do endpoint MCP.</summary>
internal sealed class McpOptions
{
    public const string SectionName = "Mcp";
    public const string EndpointPath = "/mcp";
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
    public const int DefaultMaxMonthsPerRange = 12;
    public const int DefaultRequestsPerMinute = 30;
    public const int DefaultTimeoutSeconds = 15;
    public const int DefaultMaxResponseBytes = 1024 * 1024; // 1 MiB

    public Uri? CanonicalBaseUri { get; init; }

    public string? CanonicalEndpointUrl => CanonicalBaseUri is null
        ? null
        : new Uri(CanonicalBaseUri, EndpointPath).ToString().TrimEnd('/');

    public IReadOnlyList<string> AllowedOrigins { get; init; } = [];

    public IReadOnlyList<string> AllowedHosts { get; init; } = [];

    public string? ReadOnlyConnectionString { get; init; }

    public int MaxMonthsPerRange { get; init; } = DefaultMaxMonthsPerRange;

    public int RequestsPerMinute { get; init; } = DefaultRequestsPerMinute;

    public TimeSpan CallTimeout { get; init; } = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

    public int MaxResponseBytes { get; init; } = DefaultMaxResponseBytes;

    public bool AllowHttpForTesting { get; init; }

    public static McpOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var rawBaseUrl = section["CanonicalBaseUrl"]?.Trim();
        Uri? canonicalBase = null;
        if (!string.IsNullOrWhiteSpace(rawBaseUrl)
            && Uri.TryCreate(rawBaseUrl, UriKind.Absolute, out var parsed)
            && string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(parsed.UserInfo)
            && string.IsNullOrEmpty(parsed.Query)
            && string.IsNullOrEmpty(parsed.Fragment)
            && !string.IsNullOrWhiteSpace(parsed.Host))
        {
            canonicalBase = new Uri($"{parsed.Scheme}://{parsed.Authority}/");
        }

        var allowedOrigins = ReadStringList(section, "AllowedOrigins");
        var allowedHosts = ReadStringList(section, "AllowedHosts");

        var readOnlyCs = section["ReadOnlyConnectionString"]?.Trim();
        if (string.IsNullOrWhiteSpace(readOnlyCs))
        {
            readOnlyCs = configuration.GetConnectionString("FinanceReadOnly")?.Trim();
        }

        return new McpOptions
        {
            CanonicalBaseUri = canonicalBase,
            AllowedOrigins = allowedOrigins,
            AllowedHosts = allowedHosts,
            ReadOnlyConnectionString = string.IsNullOrWhiteSpace(readOnlyCs) ? null : readOnlyCs,
            MaxMonthsPerRange = ReadPositiveInt(section["MaxMonthsPerRange"], DefaultMaxMonthsPerRange),
            RequestsPerMinute = ReadPositiveInt(section["RequestsPerMinute"], DefaultRequestsPerMinute),
            CallTimeout = TimeSpan.FromSeconds(ReadPositiveInt(section["TimeoutSeconds"], DefaultTimeoutSeconds)),
            MaxResponseBytes = ReadPositiveInt(section["MaxResponseBytes"], DefaultMaxResponseBytes),
            AllowHttpForTesting = bool.TryParse(section["AllowHttpForTesting"], out var allowHttp) && allowHttp,
        };
    }

    private static string[] ReadStringList(IConfigurationSection section, string key)
    {
        var list = section.GetSection(key).GetChildren()
            .Select(c => c.Value?.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .ToArray();

        if (list.Length > 0)
        {
            return list;
        }

        var single = section[key];
        if (string.IsNullOrWhiteSpace(single))
        {
            return [];
        }

        return single.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static int ReadPositiveInt(string? raw, int fallback)
    {
        return int.TryParse(raw, out var value) && value > 0 ? value : fallback;
    }
}
