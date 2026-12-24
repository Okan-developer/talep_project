using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TalepYonetim.Requests.Application;
using TalepYonetim.Requests.Endpoints;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests;

public static class RequestsModule
{
    public static IServiceCollection AddRequestsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<RequestsDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("Default"),
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", RequestsDbContext.Schema)));

        // Shared by every module of a request (TryAdd: the host or another module may have added them).
        services.TryAddScoped<ModuleTransaction>();
        services.TryAddScoped<DomainEventPublisher>();
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IValidator<CreateRequestInput>, CreateRequestValidator>();
        services.AddScoped<RequestNumberGenerator>();
        services.AddScoped<CreateRequestHandler>();
        services.AddScoped<MyRequestsQuery>();
        services.AddScoped<RequestDetailQuery>();
        services.AddScoped<ActorResolver>(); // spec 0010
        services.AddScoped<UnitRequestsQuery>();
        services.AddScoped<AssignableStaffQuery>();
        services.AddScoped<AssignRequestHandler>();
        services.AddScoped<ClaimRequestHandler>(); // spec 0020
        services.AddScoped<ReleaseRequestHandler>(); // spec 0023
        services.AddScoped<AssignedToMeQuery>(); // spec 0011
        services.AddScoped<ChangeStatusHandler>();
        services.AddScoped<AddCommentHandler>(); // spec 0012
        return services;
    }

    public static IEndpointRouteBuilder MapRequestsEndpoints(this IEndpointRouteBuilder app) =>
        app.MapRequestEndpoints();

    public static async Task MigrateRequestsModuleAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RequestsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
