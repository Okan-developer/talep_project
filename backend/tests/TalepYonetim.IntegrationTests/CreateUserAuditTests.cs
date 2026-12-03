using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.SharedKernel;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0006, AC-8 (R-7, R-8, BR-14): one audit entry per create, in the creating transaction, with no secret anywhere.</summary>
[Trait("Category", "Integration")]
public sealed class CreateUserAuditTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ACreate_WritesExactlyOneEntry_WithItsValues()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (admin, token) = await SignedInAdminAsync(host, client);

        using var created = await CreateUserApi.CreateAsync(
            client, token, CreateUserApi.Body("Çağla Öztürk", "Cagla@Test.Local", Finance, ["ItUnitManager", "Requester"]));
        var (id, _) = await CreateUserApi.CreatedOf(created);

        (await AuditOfAsync(connectionString, id)).ShouldBe(
        [
            ("UserCreated", admin, "Ad soyad: Çağla Öztürk; E-posta: Cagla@Test.Local; Departman: Finans; Roller: Talep Sahibi, BT Birim Yöneticisi"),
        ]);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(1);
        var occurredAt = await RequestApi.ScalarAsync<DateTime>(connectionString, "SELECT occurred_at FROM audit.audit_log");
        occurredAt.ShouldBeInRange(DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task ARefusedCreate_WritesNoEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        await host.SeedUserAsync("talep@test.local", "Requester");
        var (requesterToken, _) = await AuthClient.SignInAsync(client, "talep@test.local");

        (await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(fullName: "A"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "AYSE@test.local"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CreateUserApi.CreateAsync(client, requesterToken, CreateUserApi.Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CreateUserApi.CreateAsync(client, null, CreateUserApi.Body())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
    }

    [Fact]
    public async Task WhenTheAuditWriteFails_NoUserIsCreated()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<UserCreated>, FailingSubscriber>()); // runs after the audit entry
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var before = await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM identity.\"user\"");

        using var failed = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "yeni@test.local"));

        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM identity.\"user\"")).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM identity.user_role ur JOIN identity.\"user\" u ON u.id = ur.user_id WHERE u.email = 'yeni@test.local'")).ShouldBe(0);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
        CreateUserApi.ShouldNotHold(await failed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), "yeni@test.local");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the 500 path: the exception is logged
    public async Task NoEntry_LogLine_OrOtherResponse_HoldsTheInitialPassword_AHash_OrAToken(bool auditFails)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var logs = new LogCapture();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            logs.AddTo(services);
            if (auditFails)
            {
                services.AddScoped<IDomainEventSubscriber<UserCreated>, FailingSubscriber>();
            }
        });
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var created = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "yeni@test.local"));
        var responseText = await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var text = string.Join('\n', logs.Lines);
        text.ShouldContain("/api/admin/users"); // the capture saw the request
        if (auditFails)
        {
            created.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
            text.ShouldContain("Denetim kaydı yazılamadı (test).");
            responseText.ShouldNotContain("initialPassword");
            (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM identity.\"user\" WHERE email = 'yeni@test.local'")).ShouldBe(0);
            return;
        }

        var (id, password) = await CreateUserApi.CreatedOf(created);
        var (userToken, refresh) = await AuthClient.SignInAsync(client, "yeni@test.local", password);
        var hash = await RequestApi.ScalarAsync<string>(connectionString, $"SELECT password_hash FROM identity.\"user\" WHERE id = '{id}'");
        var audit = await RequestApi.ScalarAsync<string>(connectionString, "SELECT audit_log::text FROM audit.audit_log");
        text = string.Join('\n', logs.Lines); // the sign-in's lines too

        foreach (var secret in new[] { password, hash, token, userToken, refresh })
        {
            text.ShouldNotContain(secret);
            audit.ShouldNotContain(secret);
        }

        audit.ToLowerInvariant().ShouldNotContain("parola");
    }

    private sealed class FailingSubscriber : IDomainEventSubscriber<UserCreated>
    {
        public Task HandleAsync(UserCreated domainEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Denetim kaydı yazılamadı (test).");
    }
}
