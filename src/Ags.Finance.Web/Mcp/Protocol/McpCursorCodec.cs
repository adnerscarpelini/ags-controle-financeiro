using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ags.Finance.Web.Mcp.Protocol;

/// <summary>Codifica e valida cursores opacos vinculados à conexão, versão de permissão, ferramenta e filtros.</summary>
internal sealed class McpCursorCodec
{
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    private sealed record CursorPayload(
        Guid ConnectionId,
        int ConnectionVersion,
        string ToolName,
        string FilterHash,
        int Offset);

    public string Encode(Guid connectionId, int connectionVersion, string toolName, string filterFingerprint, int offset)
    {
        var payload = new CursorPayload(connectionId, connectionVersion, toolName, ComputeFilterHash(filterFingerprint), offset);
        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload, McpJson.SerializerOptions);
        var mac = ComputeMac(payloadBytes);

        return $"{Base64UrlEncode(payloadBytes)}.{Base64UrlEncode(mac)}";
    }

    public bool TryDecode(
        string? cursor,
        Guid expectedConnectionId,
        int expectedConnectionVersion,
        string expectedToolName,
        string expectedFilterFingerprint,
        out int offset)
    {
        offset = 0;
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        var parts = cursor.Trim().Split('.');
        if (parts.Length != 2)
        {
            return false;
        }

        if (!TryBase64UrlDecode(parts[0], out var payloadBytes) || !TryBase64UrlDecode(parts[1], out var providedMac))
        {
            return false;
        }

        var expectedMac = ComputeMac(payloadBytes);
        if (providedMac.Length != expectedMac.Length
            || !CryptographicOperations.FixedTimeEquals(providedMac, expectedMac))
        {
            return false;
        }

        CursorPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<CursorPayload>(payloadBytes, McpJson.SerializerOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        if (payload is null
            || payload.ConnectionId != expectedConnectionId
            || payload.ConnectionVersion != expectedConnectionVersion
            || !string.Equals(payload.ToolName, expectedToolName, StringComparison.Ordinal)
            || !string.Equals(payload.FilterHash, ComputeFilterHash(expectedFilterFingerprint), StringComparison.Ordinal)
            || payload.Offset < 0)
        {
            return false;
        }

        offset = payload.Offset;
        return true;
    }

    private byte[] ComputeMac(byte[] data)
    {
        return HMACSHA256.HashData(_key, data);
    }

    private static string ComputeFilterHash(string fingerprint)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint)));
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static bool TryBase64UrlDecode(string input, out byte[] bytes)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2:
                padded += "==";
                break;
            case 3:
                padded += "=";
                break;
        }

        try
        {
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}
