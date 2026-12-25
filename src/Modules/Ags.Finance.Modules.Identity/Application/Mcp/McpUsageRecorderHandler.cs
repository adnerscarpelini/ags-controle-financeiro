using Ags.Finance.Modules.Identity.Contracts;

namespace Ags.Finance.Modules.Identity.Application.Mcp;

internal sealed class McpUsageRecorderHandler(IMcpStore store) : IMcpUsageRecorder
{
    public Task RecordSuccessfulUseAsync(Guid externalId, DateTimeOffset usedAt, CancellationToken cancellationToken = default)
    {
        return store.RecordUseMonotonicAsync(externalId, usedAt.ToUniversalTime(), cancellationToken);
    }
}
