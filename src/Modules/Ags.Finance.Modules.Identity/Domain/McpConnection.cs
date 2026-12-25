using Ags.Finance.Modules.Identity.Contracts;

namespace Ags.Finance.Modules.Identity.Domain;

/// <summary>Autorização individual de um cliente MCP, vinculada ao carimbo de segurança do usuário e à geração da instalação.</summary>
internal sealed class McpConnection : Entity
{
    public const int DefaultValidityDays = 90;
    public const int MaxNameLength = 100;

    private McpConnection()
    {
        Name = string.Empty;
        TokenPrefix = string.Empty;
        SecretHash = string.Empty;
        UserSecurityStamp = string.Empty;
        PermissionsSerialized = string.Empty;
    }

    private McpConnection(
        string name,
        string tokenPrefix,
        string secretHash,
        DateTimeOffset expiresAt,
        string userSecurityStamp,
        Guid installationGeneration,
        string permissionsSerialized)
    {
        Name = name;
        TokenPrefix = tokenPrefix;
        SecretHash = secretHash;
        ExpiresAt = expiresAt.ToUniversalTime();
        UserSecurityStamp = userSecurityStamp;
        InstallationGeneration = installationGeneration;
        PermissionsSerialized = permissionsSerialized;
        Version = 1;
    }

    public string Name { get; private set; }

    public string TokenPrefix { get; private set; }

    public string SecretHash { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public int Version { get; private set; }

    public string UserSecurityStamp { get; private set; }

    public Guid InstallationGeneration { get; private set; }

    public string PermissionsSerialized { get; private set; }

    public string ShortId => ExternalId.ToString("N")[..8];

    public IReadOnlyList<string> GetPermissions()
    {
        if (string.IsNullOrWhiteSpace(PermissionsSerialized))
        {
            return [];
        }

        return PermissionsSerialized
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();
    }

    public static (McpConnection? Connection, string? Error) Create(
        string? name,
        string tokenPrefix,
        string secretHash,
        DateTimeOffset expiresAt,
        string userSecurityStamp,
        Guid installationGeneration,
        IReadOnlyCollection<string>? permissions,
        DateTimeOffset now)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            return (null, "Informe um nome para identificar a conexão MCP.");
        }

        if (trimmedName.Length > MaxNameLength)
        {
            return (null, $"O nome da conexão pode ter no máximo {MaxNameLength} caracteres.");
        }

        var normalizedExpiry = expiresAt.ToUniversalTime();
        if (normalizedExpiry <= now.ToUniversalTime())
        {
            return (null, "A validade da conexão precisa ser uma data futura.");
        }

        var (normalizedPermissions, permError) = ValidatePermissions(permissions);
        if (permError is not null)
        {
            return (null, permError);
        }

        var connection = new McpConnection(
            trimmedName,
            tokenPrefix,
            secretHash,
            normalizedExpiry,
            userSecurityStamp,
            installationGeneration,
            string.Join(',', normalizedPermissions));

        return (connection, null);
    }

    public McpConnectionStatus GetStatus(
        DateTimeOffset now,
        string? currentUserSecurityStamp,
        Guid currentInstallationGeneration)
    {
        if (RevokedAt is not null
            || InstallationGeneration != currentInstallationGeneration
            || !string.Equals(UserSecurityStamp, currentUserSecurityStamp, StringComparison.Ordinal))
        {
            return McpConnectionStatus.Revoked;
        }

        if (ExpiresAt <= now.ToUniversalTime())
        {
            return McpConnectionStatus.Expired;
        }

        return McpConnectionStatus.Active;
    }

    public bool IsValidForAuthentication(
        DateTimeOffset now,
        string currentUserSecurityStamp,
        Guid currentInstallationGeneration)
    {
        return GetStatus(now, currentUserSecurityStamp, currentInstallationGeneration) == McpConnectionStatus.Active;
    }

    public string? Update(
        DateTimeOffset expiresAt,
        IReadOnlyCollection<string>? permissions,
        DateTimeOffset now,
        string currentUserSecurityStamp,
        Guid currentInstallationGeneration)
    {
        if (GetStatus(now, currentUserSecurityStamp, currentInstallationGeneration) != McpConnectionStatus.Active)
        {
            return "Apenas conexões ativas podem ser alteradas. Crie uma nova autorização.";
        }

        var normalizedExpiry = expiresAt.ToUniversalTime();
        if (normalizedExpiry <= now.ToUniversalTime())
        {
            return "A validade da conexão precisa ser uma data futura.";
        }

        var (normalizedPermissions, permError) = ValidatePermissions(permissions);
        if (permError is not null)
        {
            return permError;
        }

        ExpiresAt = normalizedExpiry;
        PermissionsSerialized = string.Join(',', normalizedPermissions);
        Version++;
        return null;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now.ToUniversalTime();
        Version++;
    }

    public void RecordUse(DateTimeOffset usedAt)
    {
        var utc = usedAt.ToUniversalTime();
        if (LastUsedAt is null || utc > LastUsedAt.Value)
        {
            LastUsedAt = utc;
        }
    }

    private static (string[] Normalized, string? Error) ValidatePermissions(IReadOnlyCollection<string>? permissions)
    {
        if (permissions is null || permissions.Count == 0)
        {
            return ([], "Selecione pelo menos uma consulta para autorizar a conexão.");
        }

        var normalized = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var permission in permissions)
        {
            var trimmed = permission?.Trim() ?? string.Empty;
            if (!McpPermissions.IsKnown(trimmed))
            {
                return ([], $"Permissão desconhecida: '{trimmed}'.");
            }

            normalized.Add(trimmed);
        }

        return (normalized.ToArray(), null);
    }
}
