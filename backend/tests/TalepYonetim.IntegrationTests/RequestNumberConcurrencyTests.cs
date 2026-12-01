using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0004, AC-7 (R-5, BR-13): numbers are consecutive, unique under concurrency, and restart each Turkish year.</summary>
[Trait("Category", "Integration")]
public sealed class RequestNumberConcurrencyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ConcurrentRequests_GetDistinctConsecutiveNumbers()
    {
        const int count = 20;
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "paralel@test.local");
        var year = DateTimeOffset.UtcNow.AddHours(3).Year;

        var numbers = await Task.WhenAll(Enumerable.Range(0, count).Select(i => RequestApi.CreateAsync(client, token, $"Eşzamanlı talep {i}")));

        numbers.Order(StringComparer.Ordinal).ShouldBe(Enumerable.Range(1, count).Select(n => $"TLP-{year}-{n:D6}"));
    }

    [Fact]
    public async Task TheYear_IsTurkishTime_AndTheSequenceRestartsAtNewYear()
    {
        // 31 December 23:59 in Istanbul
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 31, 20, 59, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "yilbasi@test.local");

        var lastOfYear = await RequestApi.CreateAsync(client, token);
        var secondOfYear = await RequestApi.CreateAsync(client, token);
        time.Advance(TimeSpan.FromMinutes(1)); // 1 January 00:00 in Istanbul, still 31 December in UTC
        var firstOfNewYear = await RequestApi.CreateAsync(client, token);

        lastOfYear.ShouldBe("TLP-2026-000001");
        secondOfYear.ShouldBe("TLP-2026-000002");
        firstOfNewYear.ShouldBe("TLP-2027-000001");
    }
}
