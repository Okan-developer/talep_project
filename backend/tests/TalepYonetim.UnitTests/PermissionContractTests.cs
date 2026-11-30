using System.Text.Json;
using Shouldly;
using TalepYonetim.Identity.Contracts;

namespace TalepYonetim.UnitTests;

/// <summary>
/// Spec 0003, CB-1: the API contract publishes the permission names, exactly the backend's list, and
/// types the user's permissions with it — the frontend's <c>Permission</c> type is generated from this
/// document, so a renamed permission fails the frontend's checks instead of hiding a menu item.
/// Reads the document the API build writes (docs/architecture.md); building this project builds it.
/// </summary>
public sealed class PermissionContractTests
{
    private const string PermissionSchema = "Permission";

    [Fact]
    public void ThePublishedPermissionNames_AreExactlyTheBackendsPermissions()
    {
        using var document = LoadContract();
        var schema = Schemas(document).GetProperty(PermissionSchema);

        schema.GetProperty("type").GetString().ShouldBe("string");
        schema.GetProperty("enum").EnumerateArray().Select(v => v.GetString()).ToArray()
            .ShouldBe(Permissions.All.ToArray()); // same names, same order, none missing or extra
    }

    [Fact]
    public void TheUsersPermissions_AreTypedByThePublishedNames()
    {
        using var document = LoadContract();
        var permissions = Schemas(document).GetProperty("CurrentUser").GetProperty("properties").GetProperty("permissions");

        permissions.GetProperty("type").GetString().ShouldBe("array");
        permissions.GetProperty("items").GetProperty("$ref").GetString().ShouldBe($"#/components/schemas/{PermissionSchema}");
    }

    private static JsonElement Schemas(JsonDocument document) =>
        document.RootElement.GetProperty("components").GetProperty("schemas");

    private static JsonDocument LoadContract()
    {
        var relative = Path.Combine("src", "TalepYonetim.Api", "openapi", "TalepYonetim.Api.json");
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return JsonDocument.Parse(File.ReadAllText(candidate));
            }
        }

        throw new FileNotFoundException($"The API contract was not found above {AppContext.BaseDirectory}", relative);
    }
}
