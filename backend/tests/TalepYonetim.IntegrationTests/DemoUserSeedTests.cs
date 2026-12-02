using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0002, AC-1 / R-2: demo users exist in Development only, idempotently.</summary>
[Trait("Category", "Integration")]
public sealed class DemoUserSeedTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly (string Name, string Email, string Department, string Role)[] Expected =
    [
        ("Talep Sahibi", "talep.sahibi@demo.local", "Muhasebe", "Requester"),
        ("Birim Yöneticisi", "birim.yoneticisi@demo.local", "Muhasebe", "DepartmentManager"),
        ("BT Yazılım Personeli", "bt.yazilim@demo.local", "BT Yazılım", "SoftwareStaff"),
        ("BT Sistem Personeli", "bt.sistem@demo.local", "BT Sistem", "SystemStaff"),
        ("BT Yazılım Birim Yöneticisi", "bt.yazilim.yonetici@demo.local", "BT Yazılım", "ItUnitManager"),
        ("BT Sistem Birim Yöneticisi", "bt.sistem.yonetici@demo.local", "BT Sistem", "ItUnitManager"),
        ("Sistem Yöneticisi", "admin@demo.local", "BT Sistem", "Admin"),
    ];

    [Fact]
    public async Task Development_CreatesTheSevenDemoUsersWithDepartmentAndRole()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), "Development");
        host.CreateClient().Dispose(); // starts the host: migrate + seed

        var users = await ReadUsersAsync(host);

        users.ShouldBe(Expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Development_SecondStartOnTheSameDatabase_KeepsSevenUsers()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using (var first = new AuthTestHost(database, "Development"))
        {
            first.CreateClient().Dispose();
        }

        await using var second = new AuthTestHost(database, "Development");
        second.CreateClient().Dispose();

        (await ReadUsersAsync(second)).Count.ShouldBe(7);
    }

    [Fact]
    public async Task Development_ARestart_KeepsTheAdministratorsChanges_AndTheDemoListShowsThem()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using (var first = new AuthTestHost(database, "Development"))
        {
            using var client = first.CreateHttpsClient();
            var (admin, _) = await AuthClient.SignInAsync(client, "admin@demo.local", DemoUsers.Password);
            var requester = await IdOfAsync(first, "talep.sahibi@demo.local");
            var manager = await IdOfAsync(first, "birim.yoneticisi@demo.local");
            (await UserAdminApi.UpdateFreshAsync(client, admin, requester, "Ayşe Talep", UserAdminApi.Finance, "Requester", "ItUnitManager"))
                .StatusCode.ShouldBe(HttpStatusCode.OK);
            (await UserAdminApi.SetActiveFreshAsync(client, admin, manager, activate: false)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await using var second = new AuthTestHost(database, "Development");
        using var secondClient = second.CreateHttpsClient(); // starts the host: migrate + seed again
        using var list = await secondClient.GetAsync("/api/auth/demo-users", TestContext.Current.CancellationToken);
        using var body = System.Text.Json.JsonDocument.Parse(await list.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        var users = await ReadUsersAsync(second);
        users.Count.ShouldBe(7);
        users.ShouldContain(("Ayşe Talep", "talep.sahibi@demo.local", "Finans", "ItUnitManager,Requester"));
        var shown = body.RootElement.EnumerateArray().ToArray();
        shown.Select(u => u.GetProperty("email").GetString()).ShouldNotContain("birim.yoneticisi@demo.local");
        shown.Length.ShouldBe(6);
        var requesterRow = shown.Single(u => u.GetProperty("email").GetString() == "talep.sahibi@demo.local");
        requesterRow.GetProperty("fullName").GetString().ShouldBe("Ayşe Talep");
        requesterRow.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester", "ItUnitManager"]);
        shown[0].GetProperty("email").GetString().ShouldBe("talep.sahibi@demo.local");
    }

    [Fact]
    public async Task Production_CreatesNoDemoUserAndHidesTheDemoList()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), "Production");
        using var client = host.CreateClient();

        (await ReadUsersAsync(host)).ShouldBeEmpty();
        using var response = await client.GetAsync("/api/auth/demo-users", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<Guid> IdOfAsync(AuthTestHost host, string email)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByEmailAsync(email);
        return user!.Id;
    }

    private static async Task<List<(string Name, string Email, string Department, string Role)>> ReadUsersAsync(AuthTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var departments = await db.Departments.ToDictionaryAsync(d => d.Id, d => d.Name, TestContext.Current.CancellationToken);
        var result = new List<(string, string, string, string)>();
        foreach (var user in await db.Users.ToListAsync(TestContext.Current.CancellationToken))
        {
            var roles = await userManager.GetRolesAsync(user);
            result.Add((user.FullName, user.Email!, departments[user.DepartmentId], string.Join(",", roles.Order(StringComparer.Ordinal))));
        }

        return result;
    }
}
