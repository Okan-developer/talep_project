using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0007, AC-3 (R-3, G1): the signed-in user's own current record.</summary>
[Trait("Category", "Integration")]
public sealed class ProfileTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Path = "/api/auth/profile";
    private const string Email = "profil@test.local";

    [Fact]
    public async Task TheProfile_ShowsTheUsersOwnNameEmailDepartmentAndRoles()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        await host.SeedUserAsync(Email, "Requester", "DepartmentManager");
        await host.SeedUserAsync("baska@test.local", "Admin");
        using var client = host.CreateHttpsClient();
        var (access, _) = await AuthClient.SignInAsync(client, Email);

        using var response = await AuthClient.GetWithTokenAsync(client, Path, access);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        var root = body.RootElement;
        root.GetProperty("fullName").GetString().ShouldBe("Test " + Email);
        root.GetProperty("email").GetString().ShouldBe(Email);
        root.GetProperty("department").GetString().ShouldBe("Muhasebe");
        root.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["DepartmentManager", "Requester"]);
        root.EnumerateObject().Select(p => p.Name).ShouldBe(["fullName", "email", "department", "roles"], ignoreOrder: true);
    }

    [Fact]
    public async Task ANameChangedDuringTheSession_ShowsTheNextTimeTheProfileOpens()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        var (access, _) = await AuthClient.SignInAsync(client, Email);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync(Email))!;
            user.FullName = "Yeni Ad Soyad";
            (await users.UpdateAsync(user)).Succeeded.ShouldBeTrue();
        }

        using var response = await AuthClient.GetWithTokenAsync(client, Path, access);
        using var body = await RequestApi.JsonOf(response);
        body.RootElement.GetProperty("fullName").GetString().ShouldBe("Yeni Ad Soyad");
    }

    [Fact]
    public async Task WithoutSigningIn_TheProfileNeedsLogin()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await AuthClient.GetWithTokenAsync(client, Path, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
