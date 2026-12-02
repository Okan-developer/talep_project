using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0005, AC-1 (R-1): every user-administration endpoint answers 401 without a sign-in and 403 to
/// every role but Admin, and nothing changes.
/// </summary>
[Trait("Category", "Integration")]
public sealed class UserAdminAuthorizationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    public static TheoryData<string> OtherRoles => new() { "Requester", "DepartmentManager", "SoftwareStaff", "SystemStaff", "ItUnitManager" };

    [Theory]
    [MemberData(nameof(OtherRoles))]
    public async Task EveryRoleButAdmin_IsForbidden_AndChangesNothing(string role)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var target = await SeedNamedUserAsync(host, "Hedef Kullanıcı", "hedef@test.local", Accounting, "Requester");
        var token = host.CreateAccessToken(role);

        foreach (var (method, path, body) in Endpoints(target))
        {
            using var response = await SendAsync(client, method, path, token, body);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
        }

        await AssertUnchangedAsync(host, target);
    }

    [Fact]
    public async Task WithoutASignIn_EveryEndpointNeedsOne_AndChangesNothing()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var target = await SeedNamedUserAsync(host, "Hedef Kullanıcı", "hedef@test.local", Accounting, "Requester");

        foreach (var (method, path, body) in Endpoints(target))
        {
            using var response = await SendAsync(client, method, path, token: null, body);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
        }

        await AssertUnchangedAsync(host, target);
    }

    [Fact]
    public async Task AnAdmin_ReachesTheReadEndpoints()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var target = await SeedNamedUserAsync(host, "Hedef Kullanıcı", "hedef@test.local", Accounting, "Requester");
        var token = host.CreateAccessToken("Admin");

        foreach (var path in new[] { UsersPath, $"{UsersPath}/{target}", DepartmentsPath })
        {
            using var response = await SendAsync(client, HttpMethod.Get, path, token);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }
    }

    private static IEnumerable<(HttpMethod Method, string Path, object? Body)> Endpoints(Guid target)
    {
        yield return (HttpMethod.Get, UsersPath, null);
        yield return (HttpMethod.Get, $"{UsersPath}/{target}", null);
        yield return (HttpMethod.Get, DepartmentsPath, null);
        yield return (HttpMethod.Put, $"{UsersPath}/{target}", EditBody("Değişmiş Ad", Finance, ["Admin"], "x"));
        yield return (HttpMethod.Post, $"{UsersPath}/{target}/deactivate", new { version = "x" });
        yield return (HttpMethod.Post, $"{UsersPath}/{target}/activate", new { version = "x" });
    }

    private static async Task AssertUnchangedAsync(AuthTestHost host, Guid target)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(target.ToString());
        user.ShouldNotBeNull();
        user.FullName.ShouldBe("Hedef Kullanıcı");
        user.DepartmentId.ShouldBe(Accounting);
        user.IsActive.ShouldBeTrue();
        (await users.GetRolesAsync(user)).ShouldBe(["Requester"]);
    }
}
