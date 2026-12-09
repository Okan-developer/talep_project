using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TalepYonetim.Requests.Endpoints;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0004, AC-9 and AC-10 (R-7, BR-17): only one's own requests, newest first, 20 a page.</summary>
[Trait("Category", "Integration")]
public sealed class MyRequestsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheList_ShowsOnlyTheUsersOwnRequests_NewestFirst_WithTheirColumns()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        using var client = host.CreateHttpsClient();
        var (_, mine) = await RequestApi.SignedInUserAsync(host, client, "ben@test.local");
        var (_, theirs) = await RequestApi.SignedInUserAsync(host, client, "o@test.local", "Admin");

        var first = await RequestApi.CreateAsync(client, mine, "Benim ilk talebim");
        time.Advance(TimeSpan.FromMinutes(1));
        await RequestApi.CreateAsync(client, theirs, "Başkasının talebi");
        time.Advance(TimeSpan.FromMinutes(1));
        var second = await RequestApi.CreateAsync(client, mine, "Benim ikinci talebim");

        using var page = await GetPageAsync(client, mine, "");
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var items = page.RootElement.GetProperty("items").EnumerateArray().ToArray();
        items.Select(i => i.GetProperty("number").GetString()).ShouldBe([second, first]);
        var row = items[0];
        row.GetProperty("title").GetString().ShouldBe("Benim ikinci talebim");
        row.GetProperty("itUnit").GetString().ShouldBe("software");
        row.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        row.GetProperty("priority").GetString().ShouldBe("high");
        row.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        row.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 11, 30, 9, 2, 0, TimeSpan.Zero));

        using var adminPage = await GetPageAsync(client, theirs, "");
        adminPage.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString())
            .ShouldBe(["Başkasının talebi"]); // an admin's list is their own too (AC-13)
    }

    [Fact]
    public async Task TwentyOneRequests_AreTwentyOnTheFirstPageAndOneOnTheSecond_AndThePageSizeIsFixed()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "cok@test.local");
        for (var i = 1; i <= 21; i++)
        {
            await RequestApi.CreateAsync(client, token, $"Talep {i}");
        }

        using var one = await GetPageAsync(client, token, "?page=1&pageSize=5");
        using var two = await GetPageAsync(client, token, "?page=2");
        using var beyond = await GetPageAsync(client, token, "?page=3");

        one.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        one.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);
        one.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        two.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ShouldBe(["Talep 1"]);
        beyond.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task ExactlyTwentyRequests_FitOnePage()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "yirmi@test.local");
        for (var i = 1; i <= 20; i++)
        {
            await RequestApi.CreateAsync(client, token, $"Talep {i}");
        }

        using var page = await GetPageAsync(client, token, "");

        page.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task APageBelowOne_IsATurkishValidationError(string pageNumber)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "sifir@test.local");

        using var response = await AuthClient.GetWithTokenAsync(client, $"{RequestApi.MinePath}?page={pageNumber}", token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("errors").GetProperty("page").EnumerateArray().Select(m => m.GetString())
            .ShouldBe([RequestEndpoints.InvalidPage]);
    }

    [Theory]
    [InlineData("107374184")] // (page - 1) * 20 no longer fits an int from here on
    [InlineData("2147483647")]
    public async Task AHugePageNumber_IsAnEmptyPage_NotAServerError(string pageNumber)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "buyuk@test.local");
        await RequestApi.CreateAsync(client, token, "Talep 1");

        using var page = await GetPageAsync(client, token, $"?page={pageNumber}");

        page.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
        page.RootElement.GetProperty("page").GetInt32().ShouldBe(int.Parse(pageNumber, System.Globalization.CultureInfo.InvariantCulture));
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AUserWithoutRequests_GetsAnEmptyList()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "bos@test.local");

        using var page = await GetPageAsync(client, token, "");

        page.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        page.RootElement.GetProperty("hasAnyRequest").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task AManagerAndAnAssignedStaffMember_StillListOnlyTheRequestsTheyCreated()
    {
        // spec 0010, R-2 / AC-7 (G1): what the wider visibility lets them see stays out of "Taleplerim"
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var others = await RequestApi.CreateAsync(client, scene.Requester.Token, "Başkasının talebi");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, others, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var managers = await RequestApi.CreateAsync(client, scene.Manager.Token, "Yöneticinin talebi");

        using var managerPage = await GetPageAsync(client, scene.Manager.Token, "?");
        Numbers(managerPage).ShouldBe([managers]);
        managerPage.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
        using var staffPage = await GetPageAsync(client, scene.Ayse.Token, "?");
        Numbers(staffPage).ShouldBeEmpty();
        staffPage.RootElement.GetProperty("hasAnyRequest").GetBoolean().ShouldBeFalse();
        using var searched = await GetPageAsync(client, scene.Manager.Token, "?search=" + Uri.EscapeDataString("Başkasının"));
        Numbers(searched).ShouldBeEmpty();
    }

    /// <summary>The 9 statuses: the API name and the stored name (dictionary order, docs/domain.md).</summary>
    private static readonly (string Api, string Stored)[] AllStatuses =
    [
        ("pendingApproval", "PendingApproval"),
        ("forwardedToUnit", "ForwardedToUnit"),
        ("assigned", "Assigned"),
        ("inProgress", "InProgress"),
        ("awaitingInformation", "AwaitingInformation"),
        ("completed", "Completed"),
        ("closed", "Closed"),
        ("rejected", "Rejected"),
        ("cancelled", "Cancelled"),
    ];

    public static TheoryData<string, string> Statuses
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (api, stored) in AllStatuses)
            {
                data.Add(api, stored);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Statuses))]
    public async Task AStatus_ListsOnlyRequestsInThatStatus(string status, string stored)
    {
        // spec 0009, AC-1: every one of the 9 statuses filters; the others are test data (Constraints)
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "durum@test.local");
        var target = await RequestApi.CreateAsync(client, token, "Hedef talep");
        var other = await RequestApi.CreateAsync(client, token, "Diğer talep");
        await RequestApi.SetStatusAsync(connectionString, target, stored);
        await RequestApi.SetStatusAsync(connectionString, other, stored == "Closed" ? "Rejected" : "Closed");

        using var page = await GetPageAsync(client, token, $"?status={status}");

        Numbers(page).ShouldBe([target]);
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe(status);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task TheSearch_FindsByNumberOrTitle_NotByDescription()
    {
        // spec 0009, AC-2: a part of the Talep No or of the title finds; the description takes no part
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "arama@test.local");
        var printer = await RequestApi.CreateAsync(client, token, "Yazıcı çalışmıyor");
        var screen = await RequestApi.CreateAsync(client, token, "Ekran titriyor");

        using var byNumber = await GetPageAsync(client, token, Query(search: screen[^6..]));
        using var byTitle = await GetPageAsync(client, token, Query(search: "çalışmı"));
        using var byDescription = await GetPageAsync(client, token, Query(search: "kağıt sıkıştırıyor")); // ValidBody's description

        Numbers(byNumber).ShouldBe([screen]);
        Numbers(byTitle).ShouldBe([printer]);
        Numbers(byDescription).ShouldBeEmpty();
        byDescription.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task WildcardCharacters_MatchAsTyped()
    {
        // spec 0009, AC-2: "%" and "_" have no wildcard meaning
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "joker@test.local");
        var percent = await RequestApi.CreateAsync(client, token, "Disk %90 dolu");
        var underscore = await RequestApi.CreateAsync(client, token, "Dosya_adı hatası");
        await RequestApi.CreateAsync(client, token, "Sıradan bir talep");

        using var byPercent = await GetPageAsync(client, token, Query(search: "%"));
        using var byUnderscore = await GetPageAsync(client, token, Query(search: "_"));
        using var byPattern = await GetPageAsync(client, token, Query(search: "D_sk"));

        Numbers(byPercent).ShouldBe([percent]);
        Numbers(byUnderscore).ShouldBe([underscore]);
        Numbers(byPattern).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheSearch_IsTurkishCaseInsensitive_AndTrimmed()
    {
        // spec 0009, AC-3: "i" with "İ", "ı" with "I" match; "i" with "I" does not
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "turkce@test.local");
        var istanbul = await RequestApi.CreateAsync(client, token, "İSTANBUL ofisi yazıcısı");
        var light = await RequestApi.CreateAsync(client, token, "IŞIK arızası");
        var river = await RequestApi.CreateAsync(client, token, "IRMAK projesi");

        using var lowerDotted = await GetPageAsync(client, token, Query(search: "istanbul"));
        using var lowerDotless = await GetPageAsync(client, token, Query(search: "ışık"));
        using var dottedForDotless = await GetPageAsync(client, token, Query(search: "irmak"));
        using var dotlessForDotless = await GetPageAsync(client, token, Query(search: "ırmak"));
        using var prefix = await GetPageAsync(client, token, Query(search: "tlp-"));
        using var padded = await GetPageAsync(client, token, Query(search: "  ışık  "));
        using var blank = await GetPageAsync(client, token, Query(search: "   "));

        Numbers(lowerDotted).ShouldBe([istanbul]);
        Numbers(lowerDotless).ShouldBe([light]);
        Numbers(dottedForDotless).ShouldBeEmpty();
        Numbers(dotlessForDotless).ShouldBe([river]);
        Numbers(prefix).ShouldBe([river, light, istanbul]);
        Numbers(padded).ShouldBe([light]);
        Numbers(blank).ShouldBe([river, light, istanbul]);
    }

    [Fact]
    public async Task StatusAndSearch_Together_AndTheFilteredPages()
    {
        // spec 0009, AC-4: both apply; the filtered result is newest first, 20 a page
        var connectionString = await postgres.CreateDatabaseAsync();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(connectionString, time: time);
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "birlikte@test.local");
        var printers = new List<string>();
        for (var i = 1; i <= 22; i++)
        {
            printers.Add(await RequestApi.CreateAsync(client, token, $"Yazıcı {i}"));
            time.Advance(TimeSpan.FromSeconds(10)); // a distinct creation time each, well inside the token's 15 minutes
        }

        var screen = await RequestApi.CreateAsync(client, token, "Ekran titriyor"); // the status, not the search
        await RequestApi.SetStatusAsync(connectionString, printers[^1], "PendingApproval"); // the search, not the status
        var both = Query(status: "forwardedToUnit", search: "yazıcı");

        using var first = await GetPageAsync(client, token, both);
        using var second = await GetPageAsync(client, token, both + "&page=2");

        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        Numbers(first).ShouldBe(printers.Take(21).Reverse().Take(20));
        Numbers(second).ShouldBe([printers[0]]);
        Numbers(first).ShouldNotContain(screen);

        await RequestApi.SetStatusAsync(connectionString, printers[0], "PendingApproval");
        using var exactlyTwenty = await GetPageAsync(client, token, both);
        using var noSecond = await GetPageAsync(client, token, both + "&page=2");

        exactlyTwenty.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
        exactlyTwenty.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        noSecond.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task HasAnyRequest_IsTheUsersOwn_Unfiltered()
    {
        // spec 0009, AC-7: "no match" and "no request yet" differ, and only the user's own requests count
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, mine) = await RequestApi.SignedInUserAsync(host, client, "var@test.local");
        var (_, empty) = await RequestApi.SignedInUserAsync(host, client, "yok@test.local");
        await RequestApi.CreateAsync(client, mine, "Benim talebim");

        using var noMatch = await GetPageAsync(client, mine, Query(status: "closed", search: "eşleşmeyen"));
        using var noRequest = await GetPageAsync(client, empty, Query(search: "Benim"));
        using var noRequestAtAll = await GetPageAsync(client, empty, "");

        noMatch.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        noMatch.RootElement.GetProperty("hasAnyRequest").GetBoolean().ShouldBeTrue();
        noRequest.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        noRequest.RootElement.GetProperty("hasAnyRequest").GetBoolean().ShouldBeFalse();
        noRequestAtAll.RootElement.GetProperty("hasAnyRequest").GetBoolean().ShouldBeFalse();
    }

    [Theory]
    [InlineData("Requester")]
    [InlineData("Admin")]
    public async Task AnotherUsersNumberOrTitle_GivesTheSameEmptyResult_AsANonexistentTerm(string role)
    {
        // spec 0009, AC-8 (R-6, BR-17): another user's request does not show, and its existence does not leak
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, mine) = await RequestApi.SignedInUserAsync(host, client, "ben@test.local", role);
        var (_, theirs) = await RequestApi.SignedInUserAsync(host, client, "o@test.local");
        await RequestApi.CreateAsync(client, mine, "Benim talebim");
        var hidden = await RequestApi.CreateAsync(client, theirs, "Gizli Zeta projesi");

        var nonexistent = await RawPageAsync(client, mine, Query(search: "Qwxyz bulunmaz"));
        (await RawPageAsync(client, mine, Query(search: hidden))).ShouldBe(nonexistent);
        (await RawPageAsync(client, mine, Query(search: "Zeta"))).ShouldBe(nonexistent);
        (await RawPageAsync(client, mine, Query(status: "forwardedToUnit", search: hidden)))
            .ShouldBe(await RawPageAsync(client, mine, Query(status: "forwardedToUnit", search: "Qwxyz bulunmaz")));
    }

    [Fact]
    public async Task NoStatusOrSearch_ReturnsAnotherUsersRequest()
    {
        // spec 0009, AC-8: no status and search combination reaches another user's request
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, mine) = await RequestApi.SignedInUserAsync(host, client, "ben@test.local", "Admin");
        var (_, theirs) = await RequestApi.SignedInUserAsync(host, client, "o@test.local");
        await RequestApi.CreateAsync(client, mine, "Benim Zeta talebim");
        var hidden = new List<string>();
        foreach (var (_, stored) in AllStatuses)
        {
            var number = await RequestApi.CreateAsync(client, theirs, "Gizli Zeta projesi");
            await RequestApi.SetStatusAsync(connectionString, number, stored);
            hidden.Add(number);
        }

        var statuses = AllStatuses.Select(s => (string?)s.Api).Prepend(null);
        string?[] searches = [null, "Zeta", "tlp", hidden[0], "%", "_"];
        foreach (var status in statuses)
        {
            foreach (var search in searches)
            {
                using var page = await GetPageAsync(client, mine, Query(status, search));
                Numbers(page).ShouldNotContain(n => hidden.Contains(n), $"status={status}, search={search}");
            }
        }
    }

    [Theory]
    [InlineData("status", "unknown")]
    [InlineData("status", "1")]
    [InlineData("status", "PendingApproval")]
    [InlineData("status", "pending_approval")]
    [InlineData("search", "101a")]
    [InlineData("search", "101ş")]
    public async Task AnUnknownStatus_OrA101CharacterSearch_IsATurkishValidationError(string field, string value)
    {
        // spec 0009, AC-9 (R-7)
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "gecersiz@test.local");
        var query = field == "status"
            ? Query(status: value)
            : Query(search: new string(value[^1], 101));

        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath + query, token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString())
            .ShouldBe([field == "status" ? "Geçerli bir seçim yapın." : "En fazla 100 karakter olabilir."]);
    }

    [Fact]
    public async Task OtherControlCharacters_AreSearchedAsTyped()
    {
        // review 0009 round 2, L-1: only NUL is refused; a tab or another control character matches as typed (R-2)
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "sekme@test.local");
        var tabbed = await RequestApi.CreateAsync(client, token, "Yazıcı\tarızası");
        await RequestApi.CreateAsync(client, token, "Yazıcı arızası");

        using var tab = await GetPageAsync(client, token, "?search=" + Uri.EscapeDataString("cı\tar"));
        using var bell = await GetPageAsync(client, token, "?search=%07");

        Numbers(tab).ShouldBe([tabbed]);
        bell.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Theory]
    [InlineData("%00")]
    [InlineData("ab%00cd")]
    public async Task ANulInTheSearch_IsATurkishValidationError_NotA500(string encoded)
    {
        // review 0009 round 1, L-1: PostgreSQL text refuses NUL, so the search says so as a field error
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "kontrol@test.local");

        using var response = await AuthClient.GetWithTokenAsync(
            client, RequestApi.MinePath + "?search=" + encoded, token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("errors").GetProperty("search").EnumerateArray().Select(m => m.GetString())
            .ShouldBe(["Bu alanda kullanılamayan bir karakter var."]);
    }

    [Fact]
    public async Task A100CharacterSearch_IsAccepted()
    {
        // spec 0009, AC-9: 100 characters, Turkish letters counted as one, and the spaces around are trimmed
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "yuz@test.local");
        var title = new string('ğ', 100);
        var number = await RequestApi.CreateAsync(client, token, title);

        using var turkish = await GetPageAsync(client, token, Query(search: $" {title} "));
        using var latin = await GetPageAsync(client, token, Query(search: new string('a', 100)));

        Numbers(turkish).ShouldBe([number]);
        latin.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AnAnonymousRequest_Gets401()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static string Query(string? status = null, string? search = null)
    {
        var parts = new List<string>();
        if (status is not null)
        {
            parts.Add($"status={Uri.EscapeDataString(status)}");
        }

        if (search is not null)
        {
            parts.Add($"search={Uri.EscapeDataString(search)}");
        }

        return parts.Count == 0 ? "?" : "?" + string.Join('&', parts);
    }

    private static string[] Numbers(JsonDocument page) =>
        page.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("number").GetString()!).ToArray();

    private static async Task<string> RawPageAsync(HttpClient client, string token, string query)
    {
        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath + query, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonDocument> GetPageAsync(HttpClient client, string token, string query)
    {
        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath + query, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await RequestApi.JsonOf(response);
    }
}
