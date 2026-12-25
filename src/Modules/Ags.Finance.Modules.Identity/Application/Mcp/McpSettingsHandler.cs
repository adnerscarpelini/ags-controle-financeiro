using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Identity.Domain;

namespace Ags.Finance.Modules.Identity.Application.Mcp;

internal sealed class McpSettingsHandler(IMcpStore store, TimeProvider clock) : IMcpSettings
{
    public async Task<McpSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await store.GetOrCreateSettingsAsync(cancellationToken);
        return ToDto(settings);
    }

    public async Task<McpSettingsDto> SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        var settings = await store.GetOrCreateSettingsAsync(cancellationToken);
        if (enabled)
        {
            settings.Enable();
        }
        else
        {
            settings.Disable();
            await store.RevokeAllActiveAsync(clock.GetUtcNow(), cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);
        return ToDto(settings);
    }

    public async Task<McpSettingsDto> InvalidateAfterRestoreAsync(CancellationToken cancellationToken = default)
    {
        var settings = await store.GetOrCreateSettingsAsync(cancellationToken);
        settings.InvalidateForRestore();
        await store.RevokeAllActiveAsync(clock.GetUtcNow(), cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        return ToDto(settings);
    }

    private static McpSettingsDto ToDto(McpSettings settings)
    {
        return new McpSettingsDto(settings.IsEnabled, settings.InstallationGeneration, settings.UpdatedAt);
    }
}
