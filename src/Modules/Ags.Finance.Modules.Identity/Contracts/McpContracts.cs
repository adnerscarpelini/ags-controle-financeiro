namespace Ags.Finance.Modules.Identity.Contracts;

public enum McpConnectionStatus
{
    Active = 0,
    Expired = 1,
    Revoked = 2,
}

public sealed record McpSettingsDto(
    bool IsEnabled,
    Guid InstallationGeneration,
    DateTimeOffset? UpdatedAt);

public sealed record McpConnectionSummary(
    Guid ExternalId,
    string ShortId,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt,
    McpConnectionStatus Status,
    int Version,
    IReadOnlyList<string> Permissions);

public sealed record CreateMcpConnectionRequest(
    string Name,
    DateTimeOffset ExpiresAt,
    IReadOnlyCollection<string> Permissions);

public sealed record CreateMcpConnectionResult(
    McpConnectionSummary? Connection,
    string? PlainToken,
    string? Error)
{
    public bool Succeeded => Connection is not null && PlainToken is not null && Error is null;

    public static CreateMcpConnectionResult Failure(string error) => new(null, null, error);
}

public sealed record UpdateMcpConnectionRequest(
    Guid ExternalId,
    int ExpectedVersion,
    DateTimeOffset ExpiresAt,
    IReadOnlyCollection<string> Permissions);

public sealed record UpdateMcpConnectionResult(
    McpConnectionSummary? Connection,
    bool Conflict,
    string? Error)
{
    public bool Succeeded => Connection is not null && !Conflict && Error is null;

    public static UpdateMcpConnectionResult Failure(string error) => new(null, false, error);

    public static UpdateMcpConnectionResult VersionConflict(string error) => new(null, true, error);
}

public sealed record McpAuthenticatedConnection(
    Guid ExternalId,
    string Name,
    int Version,
    DateTimeOffset ExpiresAt,
    IReadOnlySet<string> Permissions);

public interface IMcpSettings
{
    Task<McpSettingsDto> GetAsync(CancellationToken cancellationToken = default);

    Task<McpSettingsDto> SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

    Task<McpSettingsDto> InvalidateAfterRestoreAsync(CancellationToken cancellationToken = default);
}

public interface IMcpConnectionManagement
{
    Task<IReadOnlyList<McpConnectionSummary>> ListAsync(CancellationToken cancellationToken = default);

    Task<CreateMcpConnectionResult> CreateAsync(CreateMcpConnectionRequest request, CancellationToken cancellationToken = default);

    Task<UpdateMcpConnectionResult> UpdateAsync(UpdateMcpConnectionRequest request, CancellationToken cancellationToken = default);

    Task<bool> RevokeAsync(Guid externalId, CancellationToken cancellationToken = default);
}

public interface IMcpConnectionAuthenticator
{
    Task<McpAuthenticatedConnection?> AuthenticateAsync(string token, CancellationToken cancellationToken = default);

    Task<McpAuthenticatedConnection?> RevalidateAsync(Guid externalId, int expectedVersion, CancellationToken cancellationToken = default);
}

public interface IMcpUsageRecorder
{
    Task RecordSuccessfulUseAsync(Guid externalId, DateTimeOffset usedAt, CancellationToken cancellationToken = default);
}
