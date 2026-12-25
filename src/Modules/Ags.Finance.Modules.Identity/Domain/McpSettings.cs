namespace Ags.Finance.Modules.Identity.Domain;

/// <summary>Estado global do serviço MCP na instalação. Começa desativado e guarda a geração da instalação.</summary>
internal sealed class McpSettings : Entity
{
    private McpSettings()
    {
    }

    private McpSettings(bool isEnabled, Guid installationGeneration)
    {
        IsEnabled = isEnabled;
        InstallationGeneration = installationGeneration;
    }

    public bool IsEnabled { get; private set; }

    public Guid InstallationGeneration { get; private set; }

    public static McpSettings CreateDefault()
    {
        return new McpSettings(false, Guid.CreateVersion7());
    }

    public void Enable()
    {
        IsEnabled = true;
    }

    public void Disable()
    {
        IsEnabled = false;
        InstallationGeneration = Guid.CreateVersion7();
    }

    public void InvalidateForRestore()
    {
        IsEnabled = false;
        InstallationGeneration = Guid.CreateVersion7();
    }
}
