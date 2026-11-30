using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Catalog.Endpoints;

/// <summary>A category as the new-request form lists it (spec 0004, R-1 / AC-2).</summary>
public sealed record CategoryView(Guid Id, string Name, ItUnit ItUnit);

public static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        // Any signed-in user: everyone may create a request (spec 0004, R-2). The fallback policy applies.
        app.MapGet("/api/catalog/categories", async (ICategoryCatalog catalog, CancellationToken cancellationToken) =>
                TypedResults.Ok((await catalog.ListAsync(cancellationToken))
                    .Select(c => new CategoryView(c.Id, c.Name, c.ItUnit))
                    .ToArray()))
            .WithName("GetCategories")
            .WithTags("Catalog");
        return app;
    }
}
