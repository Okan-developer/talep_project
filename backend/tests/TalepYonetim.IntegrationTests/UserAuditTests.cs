using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.SharedKernel;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0005, AC-9 (R-8, BR-14): every user change is audited in its own transaction, and only real changes are.</summary>
[Trait("Category", "Integration")]
public sealed class UserAuditTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task EachEditDeactivationAndReactivation_WritesOneEntry_WithOnlyTheChangedFields()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (admin, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");

        (await UpdateFreshAsync(client, token, id, "Ayşe Yılmaz", Finance, "Requester", "ItUnitManager")).Dispose();
        (await UpdateFreshAsync(client, token, id, "Ayşe Demir", Finance, "Requester", "ItUnitManager")).Dispose();
        (await SetActiveFreshAsync(client, token, id, activate: false)).Dispose();
        (await SetActiveFreshAsync(client, token, id, activate: true)).Dispose();

        var entries = await AuditOfAsync(connectionString, id);
        entries.ShouldBe(
        [
            ("UserUpdated", admin, "Departman: Muhasebe → Finans; Roller: Talep Sahibi → Talep Sahibi, BT Birim Yöneticisi"),
            ("UserUpdated", admin, "Ad soyad: Ayşe Yılmaz → Ayşe Demir"),
            ("UserDeactivated", admin, "Durum: Aktif → Pasif"),
            ("UserActivated", admin, "Durum: Pasif → Aktif"),
        ]);
        var occurredAt = await RequestApi.ScalarAsync<DateTime>(
            connectionString, $"SELECT max(occurred_at) FROM audit.audit_log WHERE subject_id = '{id}'");
        occurredAt.ShouldBeInRange(DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task ARefusedChange_AndASaveWithoutChanges_WriteNoEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (admin, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");

        (await UpdateFreshAsync(client, token, id, "Ayşe Yılmaz", Accounting, "Requester")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await UpdateFreshAsync(client, token, id, "A", Accounting, "Requester")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SetActiveFreshAsync(client, token, admin, activate: false)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await UpdateAsync(client, token, id, EditBody("Ayşe Demir", Accounting, ["Requester"], "eski-surum")))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
    }

    [Fact]
    public async Task WhenTheAuditWriteFails_TheChangeIsRolledBack()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var failure = new FailAfterAudit { Enabled = true };
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            // registered after the Audit module's subscriber, so it runs after the audit entry is written
            services.AddSingleton(failure);
            services.AddScoped<IDomainEventSubscriber<UserUpdated>, FailingSubscriber>();
            services.AddScoped<IDomainEventSubscriber<UserActivationChanged>, FailingSubscriber>();
        });
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var (_, refresh) = await AuthClient.SignInAsync(client, "ayse@test.local");
        var version = await VersionOfAsync(client, token, id);

        using var edit = await UpdateAsync(client, token, id, EditBody("Ayşe Demir", Finance, ["Admin"], version));
        using var deactivate = await SetActiveAsync(client, token, id, activate: false, version);

        edit.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        deactivate.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Ayşe Yılmaz");
        detail.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester"]);
        detail.RootElement.GetProperty("isActive").GetBoolean().ShouldBeTrue();
        detail.RootElement.GetProperty("version").GetString().ShouldBe(version);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
        using var stillOpen = await AuthClient.PostWithCookieAsync(client, RefreshPath, refresh);
        stillOpen.StatusCode.ShouldBe(HttpStatusCode.OK); // the session end was rolled back too
    }

    [Fact]
    public async Task NoEntry_HoldsAPasswordHashOrToken()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var (_, refresh) = await AuthClient.SignInAsync(client, "ayse@test.local");
        (await UpdateFreshAsync(client, token, id, "Ayşe Demir", Finance, "Admin")).Dispose();
        (await SetActiveFreshAsync(client, token, id, activate: false)).Dispose();
        var hash = await RequestApi.ScalarAsync<string>(connectionString, $"SELECT password_hash FROM identity.\"user\" WHERE id = '{id}'");

        var details = string.Join("\n", (await AuditOfAsync(connectionString, id)).Select(e => e.Details));

        details.ShouldNotBeEmpty();
        details.ShouldNotContain(AuthTestHost.Password);
        details.ShouldNotContain(hash);
        details.ShouldNotContain(refresh);
        details.ShouldNotContain(token);
        details.ToLowerInvariant().ShouldNotContain("parola");
    }

    public sealed class FailAfterAudit
    {
        public bool Enabled { get; set; }
    }

    private sealed class FailingSubscriber(FailAfterAudit failure)
        : IDomainEventSubscriber<UserUpdated>, IDomainEventSubscriber<UserActivationChanged>
    {
        public Task HandleAsync(UserUpdated domainEvent, CancellationToken cancellationToken) => Fail();

        public Task HandleAsync(UserActivationChanged domainEvent, CancellationToken cancellationToken) => Fail();

        private Task Fail() =>
            failure.Enabled ? throw new InvalidOperationException("audit follow-up failed") : Task.CompletedTask;
    }
}
