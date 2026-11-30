using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Catalog.Endpoints;
using TalepYonetim.Catalog.Infrastructure;

namespace TalepYonetim.Catalog;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("Default"),
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", CatalogDbContext.Schema)));
        services.AddScoped<ICategoryCatalog, CategoryCatalog>();
        return services;
    }

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app) =>
        app.MapCategoryEndpoints();

    /// <summary>Applies pending migrations, including the category seed (spec 0004, R-1).</summary>
    public static async Task MigrateCatalogModuleAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
