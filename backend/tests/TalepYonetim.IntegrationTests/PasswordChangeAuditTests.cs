using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0007, AC-8 (R-6, BR-14): one audit entry per change, in the changing transaction, with no secret in it.</summary>
[Trait("Category", "Integration")]
public sealed class PasswordChangeAuditTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Email = "denetim-parola@test.local";
    private const string NewPassword = "gizli-yeni-parola";

    [Fact]
    public async Task AChange_WritesExactlyOneEntry_WithoutAnySecret()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        var userId = await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var refused = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, "kisa");
        using var changed = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(1);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT action FROM audit.audit_log")).ShouldBe("PasswordChanged");
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT actor_user_id FROM audit.audit_log")).ShouldBe(userId);
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT subject_id FROM audit.audit_log")).ShouldBe(userId);

        var row = await RequestApi.ScalarAsync<string>(connectionString, "SELECT audit_log::text FROM audit.audit_log");
        row.ShouldNotContain(NewPassword);
        row.ShouldNotContain(AuthTestHost.Password);
        row.ShouldNotContain(refresh);
        var hash = await RequestApi.ScalarAsync<string>(
            connectionString, $"SELECT password_hash FROM identity.\"user\" WHERE id = '{userId}'");
        row.ShouldNotContain(hash);
    }

    [Fact]
    public async Task WhenTheAuditEntryCannotBeWritten_ThePasswordDoesNotChange_AndNoSessionEnds()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<PasswordChanged>, FailingSubscriber>()); // runs after the audit entry
        await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);
        var (_, other) = await AuthClient.SignInAsync(client, Email);

        using var failed = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword);

        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
        using var old = await AuthClient.LoginAsync(client, Email, AuthTestHost.Password);
        old.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var otherSession = await AuthClient.PostWithCookieAsync(client, "/api/auth/refresh", other);
        otherSession.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the 500 path: the exception is logged
    public async Task NoLogLine_HoldsAPassword_AHash_OrAToken(bool auditFails)
    {
        // Review round 1, F-2: AC-8 says no log line holds a password, a password hash or a token.
        var connectionString = await postgres.CreateDatabaseAsync();
        var logs = new LogCapture();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            logs.AddTo(services);
            if (auditFails)
            {
                services.AddScoped<IDomainEventSubscriber<PasswordChanged>, FailingSubscriber>();
            }
        });
        var userId = await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);
        var hashBefore = await PasswordHashAsync(connectionString, userId);

        using var wrong = await PasswordApi.ChangeAsync(client, access, refresh, "yanlis-mevcut-parola", NewPassword);
        using var changed = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword);

        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        changed.StatusCode.ShouldBe(auditFails ? HttpStatusCode.InternalServerError : HttpStatusCode.NoContent);
        var hashAfter = await PasswordHashAsync(connectionString, userId);
        var text = string.Join('\n', logs.Lines);
        text.ShouldContain("/api/auth/password"); // the capture saw the requests
        if (auditFails)
        {
            text.ShouldContain("Denetim kaydı yazılamadı (test).");
        }

        foreach (var secret in new[] { AuthTestHost.Password, NewPassword, "yanlis-mevcut-parola", refresh, access, hashBefore, hashAfter })
        {
            text.ShouldNotContain(secret);
        }
    }

    private static Task<string> PasswordHashAsync(string connectionString, Guid userId) =>
        RequestApi.ScalarAsync<string>(connectionString, $"SELECT password_hash FROM identity.\"user\" WHERE id = '{userId}'");

    private sealed class FailingSubscriber : IDomainEventSubscriber<PasswordChanged>
    {
        public Task HandleAsync(PasswordChanged domainEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Denetim kaydı yazılamadı (test).");
    }
}
