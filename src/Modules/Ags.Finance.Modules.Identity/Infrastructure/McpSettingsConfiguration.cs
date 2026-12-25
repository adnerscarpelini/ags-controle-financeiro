using Ags.Finance.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ags.Finance.Modules.Identity.Infrastructure;

internal sealed class McpSettingsConfiguration : IEntityTypeConfiguration<McpSettings>
{
    public void Configure(EntityTypeBuilder<McpSettings> builder)
    {
        builder.ToTable("mcp_settings");
        builder.Property(s => s.IsEnabled).IsRequired();
        builder.Property(s => s.InstallationGeneration).IsRequired();
    }
}
