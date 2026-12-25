using System.Security.Cryptography;
using System.Text;

namespace Ags.Finance.Modules.Identity.Domain;

/// <summary>Gera e verifica credenciais Bearer opacas para conexões MCP sem guardar o segredo em texto claro.</summary>
internal static class McpTokenCodec
{
    public const string TokenPrefixMarker = "ags_mcp_";
    private const int PrefixByteLength = 6;
    private const int SecretByteLength = 32;

    public static (string PlainToken, string LookupPrefix, string SecretHash) Generate()
    {
        var prefixBytes = RandomNumberGenerator.GetBytes(PrefixByteLength);
        var secretBytes = RandomNumberGenerator.GetBytes(SecretByteLength);
        var lookupPrefix = Convert.ToHexStringLower(prefixBytes);
        var secretPart = Base64UrlEncode(secretBytes);
        var plainToken = $"{TokenPrefixMarker}{lookupPrefix}_{secretPart}";
        var secretHash = ComputeHash(plainToken);
        return (plainToken, lookupPrefix, secretHash);
    }

    public static bool TryExtractLookupPrefix(string? token, out string lookupPrefix)
    {
        lookupPrefix = string.Empty;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var trimmed = token.Trim();
        if (!trimmed.StartsWith(TokenPrefixMarker, StringComparison.Ordinal))
        {
            return false;
        }

        var rest = trimmed.AsSpan(TokenPrefixMarker.Length);
        var separatorIndex = rest.IndexOf('_');
        if (separatorIndex != PrefixByteLength * 2 || separatorIndex + 1 >= rest.Length)
        {
            return false;
        }

        lookupPrefix = rest[..separatorIndex].ToString();
        return true;
    }

    public static bool Verify(string plainToken, string expectedHash)
    {
        if (string.IsNullOrWhiteSpace(plainToken) || string.IsNullOrWhiteSpace(expectedHash))
        {
            return false;
        }

        var candidate = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken.Trim()));
        byte[] expected;
        try
        {
            expected = Convert.FromHexString(expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }

        return candidate.Length == expected.Length
            && CryptographicOperations.FixedTimeEquals(candidate, expected);
    }

    private static string ComputeHash(string plainToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
        return Convert.ToHexStringLower(bytes);
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
