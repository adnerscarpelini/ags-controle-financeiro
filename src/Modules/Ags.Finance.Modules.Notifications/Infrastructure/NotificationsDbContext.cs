using Microsoft.EntityFrameworkCore;

namespace Ags.Finance.Modules.Notifications.Infrastructure;

internal sealed class NotificationsDbContext : DbContext
{
    public const string Schema = "notifications";
    public const string MigrationsHistoryTable = "__ef_migrations";

    public NotificationsDbContext(DbContextOptions<NotificationsDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        PersistenceConventions.IgnoreEntityBase(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationsDbContext).Assembly);
        PersistenceConventions.ApplyEntityRules(modelBuilder);
    }
}
