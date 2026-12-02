using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0007, AC-6 (R-5, G3, G4): a wrong current password counts towards the login lockout, mixed
/// with login failures; a lock refuses the right password too but leaves the open session alone.
/// </summary>
[Trait("Category", "Integration")]
public sealed class PasswordChangeLockoutTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Email = "kilit-parola@test.local";
    private const string Wrong = "Yanlis.Parola1!";
    private const string NewPassword = "yepyeni-parola";

    [Fact]
    public async Task AWrongCurrentPassword_IsRefused_AndThePasswordStays()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var refused = await PasswordApi.ChangeAsync(client, access, refresh, Wrong, NewPassword);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PasswordApi.CodeOf(refused)).ShouldBe("wrong_current_password");
        (await PasswordApi.FieldErrorOf(refused, "currentPassword")).ShouldBe("Mevcut parola hatalı.");
        (await FailedCountAsync(host)).ShouldBe(1);
        using var stillOld = await AuthClient.LoginAsync(client, Email, AuthTestHost.Password);
        stillOld.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FiveMixedFailures_LockTheAccount_ForTheFormAndForLogin_ButTheOpenSessionGoesOn()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        for (var i = 0; i < 2; i++)
        {
            (await AuthClient.LoginAsync(client, Email, Wrong)).Dispose();
        }

        for (var i = 0; i < 3; i++)
        {
            (await PasswordApi.ChangeAsync(client, access, refresh, Wrong, NewPassword)).Dispose();
        }

        using var rightButLocked = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword);
        rightButLocked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PasswordApi.CodeOf(rightButLocked)).ShouldBe("account_locked");
        (await PasswordApi.FieldErrorOf(rightButLocked, "currentPassword"))
            .ShouldBe("Hesap geçici olarak kilitlendi. 15 dakika sonra tekrar deneyin.");

        using var login = await AuthClient.LoginAsync(client, Email, AuthTestHost.Password);
        (await PasswordApi.CodeOf(login)).ShouldBe("account_locked");

        using var refreshed = await AuthClient.PostWithCookieAsync(client, "/api/auth/refresh", refresh);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK); // the lock does not end the open session (G3)

        (await RequestApi.ScalarAsync<long>(_connectionString!, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0); // G4
    }

    [Fact]
    public async Task ASuccessfulChange_ResetsTheCounter()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);
        for (var i = 0; i < 4; i++)
        {
            (await PasswordApi.ChangeAsync(client, access, refresh, Wrong, NewPassword)).Dispose();
        }

        (await FailedCountAsync(host)).ShouldBe(4); // VERIFY round 1, V-2b: the counter really counted first

        using var changed = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword);

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FailedCountAsync(host)).ShouldBe(0);
    }

    private string? _connectionString;

    private async Task<AuthTestHost> StartAsync()
    {
        _connectionString = await postgres.CreateDatabaseAsync();
        var host = new AuthTestHost(_connectionString);
        await host.SeedUserAsync(Email, "Requester");
        return host;
    }

    private static async Task<int> FailedCountAsync(AuthTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        return await users.GetAccessFailedCountAsync((await users.FindByEmailAsync(Email))!);
    }
}
