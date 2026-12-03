using Ags.Finance.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ags.Finance.Modules.Notifications.Infrastructure;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ReferenceDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.Title).HasMaxLength(Notification.TitleMaxLength).IsRequired();
        builder.Property(x => x.Content).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.ReadAt);
        builder.Ignore(x => x.IsRead);
        builder.HasIndex(x => new { x.Kind, x.ReferenceDate }).IsUnique();
        builder.HasIndex(x => x.ReferenceDate);
    }
}
