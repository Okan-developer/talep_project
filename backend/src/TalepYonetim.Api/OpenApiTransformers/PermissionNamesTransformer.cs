using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using TalepYonetim.Identity.Contracts;

namespace TalepYonetim.Api.OpenApiTransformers;

/// <summary>
/// Spec 0003: publishes the permission names as a <c>Permission</c> string enum and types the user's
/// <c>permissions</c> with it, so the frontend's generated <c>Permission</c> type is the backend's
/// <see cref="Permissions.All"/> — a renamed permission fails the frontend's checks (B-10).
/// </summary>
internal sealed class PermissionNamesTransformer : IOpenApiDocumentTransformer
{
    public const string SchemaName = "Permission";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        document.Components.Schemas[SchemaName] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Enum = Permissions.All.Select(name => (JsonNode)JsonValue.Create(name)).ToList(),
        };

        if (document.Components.Schemas.TryGetValue("CurrentUser", out var user)
            && user.Properties?.TryGetValue("permissions", out var permissions) == true
            && permissions is OpenApiSchema array)
        {
            array.Items = new OpenApiSchemaReference(SchemaName, document);
        }
        else
        {
            throw new InvalidOperationException("The CurrentUser schema has no permissions array to type (spec 0003).");
        }

        return Task.CompletedTask;
    }
}
