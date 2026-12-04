using Ags.Finance.Modules.Notifications.Application;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DailyTips;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DueItems;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.MonthClosing;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;
using Ags.Finance.Modules.Notifications.Application.ReadNotifications;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Notifications.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Ags.Finance.Modules.Notifications;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AuditTimestampsInterceptor>();
        services.TryAddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddDbContextFactory<NotificationsDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(), npgsql => npgsql.MigrationsHistoryTable(NotificationsDbContext.MigrationsHistoryTable, NotificationsDbContext.Schema))
            .AddInterceptors(provider.GetRequiredService<AuditTimestampsInterceptor>()));

        services.AddScoped<INotificationStore, NotificationStore>();
        services.AddScoped<INotifications, NotificationInboxReader>();

        // Geradores da rotina diária, na ordem em que rodam. Cada um depende só dos Contracts que já fazem as contas.
        services.AddScoped<ISpendingReader, SpendingReader>();
        services.AddScoped<INotificationGenerator, DueItemsGenerator>();
        services.AddScoped<INotificationGenerator, DailyTipsGenerator>();
        services.AddScoped<INotificationGenerator, MonthClosingGenerator>();
        services.AddScoped<INotificationRoutine, NotificationRoutine>();
        return services;
    }

    public static async Task MigrateNotificationsModuleAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<NotificationsDbContext>>().CreateDbContextAsync(cancellationToken);
        await using (context)
        {
            await context.Database.MigrateAsync(cancellationToken);
        }
    }
}
