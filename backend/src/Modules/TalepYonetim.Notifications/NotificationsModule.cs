using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TalepYonetim.Notifications.Application;
using TalepYonetim.Notifications.Contracts;
using TalepYonetim.Notifications.Endpoints;
using TalepYonetim.Notifications.Infrastructure;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Notifications;

/// <summary>Spec 0015: in-app notifications of the request events (BR-15).</summary>
public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<NotificationsDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("Default"),
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", NotificationsDbContext.Schema)));
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<INotificationChannel, InAppNotificationChannel>();
        services.AddScoped<IDomainEventSubscriber<RequestCreated>, RequestNotificationHandlers>();
        services.AddScoped<IDomainEventSubscriber<RequestAssigned>, RequestNotificationHandlers>();
        services.AddScoped<IDomainEventSubscriber<RequestStatusChanged>, RequestNotificationHandlers>();
        services.AddScoped<IDomainEventSubscriber<RequestReleased>, RequestNotificationHandlers>(); // spec 0023
        services.AddScoped<NotificationQueries>();
        services.AddScoped<MarkReadHandlers>();
        services.AddOptions<NotificationCleanupOptions>().BindConfiguration(NotificationCleanupOptions.Section); // spec 0029
        services.AddHostedService<NotificationCleanup>();
        return services;
    }

    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder app) =>
        app.MapNotificationEndpoints();

    public static async Task MigrateNotificationsModuleAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
