using Ags.Finance.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ags.Finance.Modules.Identity.Infrastructure;

internal sealed class McpConnectionConfiguration : IEntityTypeConfiguration<McpConnection>
{
    public void Configure(EntityTypeBuilder<McpConnection> builder)
    {
        builder.ToTable("mcp_connections");
        builder.Property(c => c.Name).IsRequired().HasMaxLength(McpConnection.MaxNameLength);
        builder.Property(c => c.TokenPrefix).IsRequired().HasMaxLength(32);
        builder.Property(c => c.SecretHash).IsRequired().HasMaxLength(128);
        builder.Property(c => c.ExpiresAt).IsRequired();
        builder.Property(c => c.Version).IsRequired().IsConcurrencyToken();
        builder.Property(c => c.UserSecurityStamp).IsRequired().HasMaxLength(64);
        builder.Property(c => c.InstallationGeneration).IsRequired();
        builder.Property(c => c.PermissionsSerialized).IsRequired();
        builder.HasIndex(c => c.TokenPrefix).IsUnique();
    }
}
