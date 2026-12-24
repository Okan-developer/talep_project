using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TalepYonetim.Audit.Application;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit;

public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AuditDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("Default"),
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AuditDbContext.Schema)));
        services.AddScoped<IDomainEventSubscriber<RequestCreated>, RequestCreatedAuditHandler>();
        services.AddScoped<IDomainEventSubscriber<RequestAssigned>, RequestAssignedAuditHandler>(); // spec 0010
        services.AddScoped<IDomainEventSubscriber<RequestStatusChanged>, RequestStatusChangedAuditHandler>(); // spec 0011
        services.AddScoped<IDomainEventSubscriber<RequestReleased>, RequestReleasedAuditHandler>(); // spec 0023
        services.AddScoped<IDomainEventSubscriber<UserCreated>, UserAuditHandlers>(); // spec 0006
        services.AddScoped<IDomainEventSubscriber<UserUpdated>, UserAuditHandlers>(); // spec 0005
        services.AddScoped<IDomainEventSubscriber<UserActivationChanged>, UserAuditHandlers>();
        services.AddScoped<IDomainEventSubscriber<PasswordChanged>, PasswordChangedAuditHandler>(); // spec 0007
        return services;
    }

    public static async Task MigrateAuditModuleAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
