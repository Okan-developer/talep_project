using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0004, AC-8 (R-6, BR-14): the history line and the audit entry are written in the creating
/// transaction — both or neither, and a failed creation gives its number back.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RequestAuditTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Creating_WritesOneHistoryLineAndOneAuditEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (userId, token) = await RequestApi.SignedInUserAsync(host, client, "denetim@test.local");

        var number = await RequestApi.CreateAsync(client, token);

        var requestId = await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT id FROM requests.request WHERE number = '{number}'");
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT kind || '/' || status FROM requests.request_history")).ShouldBe("Created/ForwardedToUnit");
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(1);
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT subject_id FROM audit.audit_log")).ShouldBe(requestId);
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT actor_user_id FROM audit.audit_log")).ShouldBe(userId);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT action FROM audit.audit_log")).ShouldBe("RequestStatusChanged");
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT details FROM audit.audit_log")).ShouldBe($"{number}: (yeni) → forwardedToUnit");
    }

    [Fact]
    public async Task AFailureAfterTheAuditEntry_RollsBackTheRequest_ItsHistory_TheAuditEntry_AndTheNumber()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var failure = new FailAfterAudit { Enabled = true };
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            // registered after the Audit module's subscriber, so it runs after the audit entry is written
            services.AddSingleton(failure);
            services.AddScoped<IDomainEventSubscriber<RequestCreated>, FailingSubscriber>();
        });
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "geri@test.local");

        using var failed = await RequestApi.PostAsync(client, token, RequestApi.ValidBody());

        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request")).ShouldBe(0);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request_history")).ShouldBe(0);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);

        failure.Enabled = false;
        var number = await RequestApi.CreateAsync(client, token);
        number.ShouldEndWith("-000001");
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(1);
    }

    public sealed class FailAfterAudit
    {
        public bool Enabled { get; set; }
    }

    private sealed class FailingSubscriber(FailAfterAudit failure) : IDomainEventSubscriber<RequestCreated>
    {
        public Task HandleAsync(RequestCreated domainEvent, CancellationToken cancellationToken) =>
            failure.Enabled ? throw new InvalidOperationException("test failure after the audit entry") : Task.CompletedTask;
    }
}
