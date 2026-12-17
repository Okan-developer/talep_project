using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0010, AC-1 / AC-2 (R-1, R-3): "Birim Talepleri" — the managed unit's requests, and who gets none.
/// Spec 0016: its status filter and search.
/// </summary>
[Trait("Category", "Integration")]
public sealed class UnitRequestsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AManager_SeesEveryRequestOfTheirUnit_InEveryStatus_NewestFirst_AndNothingOfTheOther()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        var first = await RequestApi.CreateAsync(client, scene.Requester.Token, "Birinci");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);
        var own = await RequestApi.CreateAsync(client, scene.Manager.Token, "Yöneticinin kendi talebi");
        var completed = await RequestApi.CreateAsync(client, scene.Requester.Token, "Tamamlanan");
        await RequestApi.SetStatusAsync(connectionString, completed, "Completed");

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Manager.Token);
        RequestApi.NumbersOf(page).ShouldBe([completed, own, first]);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("software");
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(3);
        page.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);

        var row = page.RootElement.GetProperty("items")[2];
        row.GetProperty("title").GetString().ShouldBe("Birinci");
        row.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        row.GetProperty("requesterName").GetString().ShouldBe(UnitScene.RequesterName);
        row.GetProperty("priority").GetString().ShouldBe("high");
        row.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        row.GetProperty("assigneeName").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        row.TryGetProperty("createdAt", out _).ShouldBeTrue();
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("completed");

        using var systemPage = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.SystemManager.Token);
        RequestApi.NumbersOf(systemPage).ShouldBe([system]);
        systemPage.RootElement.GetProperty("unit").GetString().ShouldBe("system");
    }

    [Fact]
    public async Task TwentyOneRequests_LeaveOneOnTheSecondPage()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var oldest = await RequestApi.CreateAsync(client, scene.Requester.Token, "En eski");
        for (var i = 0; i < 20; i++)
        {
            await RequestApi.CreateAsync(client, scene.Requester.Token, $"Talep {i}");
        }

        using var second = await UserAdminApi.GetJsonAsync(client, $"{RequestApi.UnitPath}?page=2", scene.Manager.Token);
        RequestApi.NumbersOf(second).ShouldBe([oldest]);
        second.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        second.RootElement.GetProperty("page").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AManagerOutsideTheItDepartments_AndTheAdmin_ManageNoUnit_AndSeeNoRequest()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);
        var (_, outside) = await RequestApi.SignedInNamedAsync(host, client, "Finans Yöneticisi", "finans@test.local", UserAdminApi.Finance, "ItUnitManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { outside, admin })
        {
            using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, token);
            page.RootElement.GetProperty("unit").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
            RequestApi.NumbersOf(page).ShouldBeEmpty();
            page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        }
    }

    [Fact]
    public async Task AManagerOfAnEmptyUnit_GetsTheUnitAndNoRequest()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token); // a BT Yazılım request: not BT Sistem's

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.SystemManager.Token);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("system");
        RequestApi.NumbersOf(page).ShouldBeEmpty();
    }

    [Fact]
    public async Task RolesWithoutTheUnitPermission_AreForbidden()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        foreach (var token in new[] { scene.Requester.Token, scene.Ayse.Token })
        {
            using var response = await RequestApi.GetAsync(client, token, RequestApi.UnitPath);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var anonymous = await client.GetAsync(RequestApi.UnitPath, TestContext.Current.CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ADepartmentChange_AppliesFromTheNextRequest()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);

        await host.MoveToDepartmentAsync(scene.Manager.Id, RequestApi.ItSystem);

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Manager.Token);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("system");
        RequestApi.NumbersOf(page).ShouldBeEmpty();
    }

    [Fact]
    public async Task APageBelowOne_IsRefused()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        using var response = await RequestApi.GetAsync(client, scene.Manager.Token, $"{RequestApi.UnitPath}?page=0");
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>Spec 0016, R-1: the 9 statuses in dictionary order, as the API names and the database stores them.</summary>
    public static TheoryData<string, string> Statuses => new()
    {
        { "pendingApproval", "PendingApproval" },
        { "forwardedToUnit", "ForwardedToUnit" },
        { "assigned", "Assigned" },
        { "inProgress", "InProgress" },
        { "awaitingInformation", "AwaitingInformation" },
        { "completed", "Completed" },
        { "closed", "Closed" },
        { "rejected", "Rejected" },
        { "cancelled", "Cancelled" },
    };

    [Theory]
    [MemberData(nameof(Statuses))]
    public async Task AStatus_ListsOnlyTheUnitsRequestsInThatStatus(string status, string stored)
    {
        // spec 0016, AC-1 and AC-9: each of the 9 statuses filters and is accepted; those not reachable today are test
        // data (Constraints)
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var target = await UnitRequestAsync(client, connectionString, scene, "Hedef talep", stored);
        await UnitRequestAsync(client, connectionString, scene, "Diğer talep", stored == "Closed" ? "Completed" : "Closed");
        var other = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Öbür birimin talebi");
        await RequestApi.SetStatusAsync(connectionString, other, stored);

        using var page = await PageAsync(client, scene.Manager.Token, Query(status: status));

        RequestApi.NumbersOf(page).ShouldBe([target]);
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe(status);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("software");
    }

    [Fact]
    public async Task TheSearch_FindsByNumberOrTitle_NotByDescriptionRequesterOrAssignee()
    {
        // spec 0016, AC-2: a part of the Talep No or of the title finds; the description, the requester's and the
        // assignee's names do not
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var printer = await UnitRequestAsync(client, connectionString, scene, "Yazıcı çalışmıyor");
        var screen = await UnitRequestAsync(client, connectionString, scene, "Ekran titriyor");
        await RequestApi.SetAssigneeAsync(connectionString, screen, scene.Ayse.Id);
        await RequestApi.SetStatusAsync(connectionString, screen, "Assigned");

        using var byNumber = await PageAsync(client, scene.Manager.Token, Query(search: screen[^6..]));
        using var byTitle = await PageAsync(client, scene.Manager.Token, Query(search: "çalışmı"));
        using var byDescription = await PageAsync(client, scene.Manager.Token, Query(search: "kağıt sıkıştırıyor")); // ValidBody's description
        using var byRequester = await PageAsync(client, scene.Manager.Token, Query(search: "Rana"));
        using var byAssignee = await PageAsync(client, scene.Manager.Token, Query(search: "Ayşe"));

        RequestApi.NumbersOf(byNumber).ShouldBe([screen]);
        RequestApi.NumbersOf(byTitle).ShouldBe([printer]);
        RequestApi.NumbersOf(byDescription).ShouldBeEmpty();
        RequestApi.NumbersOf(byRequester).ShouldBeEmpty();
        RequestApi.NumbersOf(byAssignee).ShouldBeEmpty();
    }

    [Fact]
    public async Task WildcardCharacters_MatchAsTyped()
    {
        // spec 0016, AC-2: "%" and "_" have no wildcard meaning
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var percent = await UnitRequestAsync(client, connectionString, scene, "Disk %90 dolu");
        var underscore = await UnitRequestAsync(client, connectionString, scene, "Dosya_adı hatası");
        await UnitRequestAsync(client, connectionString, scene, "Sıradan bir talep");

        using var byPercent = await PageAsync(client, scene.Manager.Token, Query(search: "%"));
        using var byUnderscore = await PageAsync(client, scene.Manager.Token, Query(search: "_"));
        using var byPattern = await PageAsync(client, scene.Manager.Token, Query(search: "D_sk"));

        RequestApi.NumbersOf(byPercent).ShouldBe([percent]);
        RequestApi.NumbersOf(byUnderscore).ShouldBe([underscore]);
        RequestApi.NumbersOf(byPattern).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheSearch_IsTurkishCaseInsensitive_AndTrimmed()
    {
        // spec 0016, AC-3: "i" with "İ", "ı" with "I" match; "i" with "I" does not; spaces around are ignored
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var istanbul = await UnitRequestAsync(client, connectionString, scene, "İSTANBUL ofisi yazıcısı");
        var light = await UnitRequestAsync(client, connectionString, scene, "IŞIK arızası");
        var river = await UnitRequestAsync(client, connectionString, scene, "IRMAK projesi");

        using var lowerDotted = await PageAsync(client, scene.Manager.Token, Query(search: "istanbul"));
        using var lowerDotless = await PageAsync(client, scene.Manager.Token, Query(search: "ışık"));
        using var dottedForDotless = await PageAsync(client, scene.Manager.Token, Query(search: "irmak"));
        using var prefix = await PageAsync(client, scene.Manager.Token, Query(search: "tlp-"));
        using var padded = await PageAsync(client, scene.Manager.Token, Query(search: "  ışık  "));
        using var blank = await PageAsync(client, scene.Manager.Token, Query(search: "   "));

        RequestApi.NumbersOf(lowerDotted).ShouldBe([istanbul]);
        RequestApi.NumbersOf(lowerDotless).ShouldBe([light]);
        RequestApi.NumbersOf(dottedForDotless).ShouldBeEmpty();
        RequestApi.NumbersOf(prefix).ShouldBe([river, light, istanbul]);
        RequestApi.NumbersOf(padded).ShouldBe([light]);
        RequestApi.NumbersOf(blank).ShouldBe([river, light, istanbul]);
    }

    [Fact]
    public async Task StatusAndSearch_Together_AndTheFilteredPages()
    {
        // spec 0016, AC-4: both apply; the filtered result is newest first, 20 a page
        var connectionString = await postgres.CreateDatabaseAsync();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(connectionString, time: time);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var printers = new List<string>();
        for (var i = 1; i <= 22; i++)
        {
            printers.Add(await RequestApi.CreateAsync(client, scene.Requester.Token, $"Yazıcı {i}"));
            time.Advance(TimeSpan.FromSeconds(10)); // a distinct creation time each, well inside the token's 15 minutes
        }

        var screen = await RequestApi.CreateAsync(client, scene.Requester.Token, "Ekran titriyor"); // the status, not the search
        await RequestApi.SetStatusAsync(connectionString, printers[^1], "Completed"); // the search, not the status
        var both = Query(status: "forwardedToUnit", search: "yazıcı");

        using var first = await PageAsync(client, scene.Manager.Token, both);
        using var second = await PageAsync(client, scene.Manager.Token, both + "&page=2");

        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        RequestApi.NumbersOf(first).ShouldBe(printers.Take(21).Reverse().Take(20));
        RequestApi.NumbersOf(second).ShouldBe([printers[0]]);
        RequestApi.NumbersOf(first).ShouldNotContain(screen);

        await RequestApi.SetStatusAsync(connectionString, printers[0], "Completed");
        using var exactlyTwenty = await PageAsync(client, scene.Manager.Token, both);
        using var noSecond = await PageAsync(client, scene.Manager.Token, both + "&page=2");

        exactlyTwenty.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
        exactlyTwenty.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        noSecond.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task HasAnyInUnit_IsTheManagedUnits_Unfiltered()
    {
        // spec 0016, AC-7: "no match" and "nothing in the unit" differ, and only the managed unit's requests count
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token, "BT Yazılım talebi");

        using var noMatch = await PageAsync(client, scene.Manager.Token, Query(status: "closed", search: "eşleşmeyen"));
        using var allOfThem = await PageAsync(client, scene.Manager.Token, "");
        using var emptyUnit = await PageAsync(client, scene.SystemManager.Token, Query(search: "Yazılım"));
        using var emptyUnitAll = await PageAsync(client, scene.SystemManager.Token, "");

        noMatch.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        noMatch.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeTrue();
        allOfThem.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeTrue();
        emptyUnit.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeFalse();
        emptyUnitAll.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task TheOtherUnitsNumberOrTitle_GivesTheSameEmptyResult_AsANonexistentTerm()
    {
        // spec 0016, AC-8 (R-6, BR-17): the other unit's request does not show, and its existence does not leak — also
        // the manager's own request to the other unit, which the manager may see as its requester (plan 0016, Risk 5)
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token, "Birimin işi");
        var other = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Gizli Zeta sunucusu");
        var managersOwn = await RequestApi.CreateSystemAsync(client, scene.Manager.Token, "Yöneticinin Omega sunucusu");

        var nonexistent = await RawPageAsync(client, scene.Manager.Token, Query(search: "Qwxyz bulunmaz"));
        (await RawPageAsync(client, scene.Manager.Token, Query(search: other))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Manager.Token, Query(search: "Zeta"))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Manager.Token, Query(search: managersOwn))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Manager.Token, Query(search: "Omega"))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Manager.Token, Query(status: "forwardedToUnit", search: other)))
            .ShouldBe(await RawPageAsync(client, scene.Manager.Token, Query(status: "forwardedToUnit", search: "Qwxyz bulunmaz")));
    }

    [Fact]
    public async Task TheOtherUnitsRequests_AreInNoCombination_AndFollowADepartmentChange()
    {
        // spec 0016, AC-8: no status and search combination reaches the other unit's requests, also those the manager
        // opened and so may see as their requester; the manager's unit shows exactly where status and search match
        // (the filter works at all); after a department change the former unit's requests are in no combination
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var hidden = new List<string>();
        foreach (var (_, stored) in AllStatusNames)
        {
            foreach (var token in new[] { scene.Requester.Token, scene.Manager.Token })
            {
                var number = await RequestApi.CreateSystemAsync(client, token, "Zeta sunucu talebi");
                await RequestApi.SetStatusAsync(connectionString, number, stored);
                hidden.Add(number);
            }
        }

        var own = await UnitRequestAsync(client, connectionString, scene, "Zeta yazılım işi", "InProgress");

        string?[] searches = [null, "Zeta", "sunucu", "tlp", hidden[0], "%", "_"];
        foreach (var status in AllStatusNames.Select(s => (string?)s.Api).Prepend(null))
        {
            foreach (var search in searches)
            {
                var ownMatches = (status is null or "inProgress") && (search is null or "Zeta" or "tlp");
                string[] expected = ownMatches ? [own] : [];
                var because = $"status={status}, search={search}";
                using var page = await PageAsync(client, scene.Manager.Token, Query(status, search));
                RequestApi.NumbersOf(page).ShouldNotContain(n => hidden.Contains(n), because);
                RequestApi.NumbersOf(page).ShouldBe(expected, because);
                page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(expected.Length, because);
            }
        }

        await host.MoveToDepartmentAsync(scene.Manager.Id, RequestApi.ItSystem);
        foreach (var status in new string?[] { null, "inProgress" })
        {
            foreach (var search in new string?[] { null, "Zeta", own })
            {
                using var page = await PageAsync(client, scene.Manager.Token, Query(status, search));
                RequestApi.NumbersOf(page).ShouldNotContain(own, $"status={status}, search={search}");
                page.RootElement.GetProperty("unit").GetString().ShouldBe("system");
            }
        }

        using var nowSystem = await PageAsync(client, scene.Manager.Token, Query(search: "Zeta"));
        RequestApi.NumbersOf(nowSystem).ShouldBe(hidden.AsEnumerable().Reverse()); // the new unit's, newest first
    }

    [Fact]
    public async Task WithoutAManagedUnit_AFilteredRequest_GetsNoUnitAndNoRequest()
    {
        // spec 0016, AC-8 and AC-7: a manager outside the IT departments and the admin manage no unit, filtered too
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token, "Zeta yazılım işi");
        var (_, outside) = await RequestApi.SignedInNamedAsync(host, client, "Finans Yöneticisi", "finans@test.local", UserAdminApi.Finance, "ItUnitManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { outside, admin })
        {
            foreach (var query in new[] { Query(status: "forwardedToUnit"), Query(search: "Zeta"), Query("forwardedToUnit", number) })
            {
                using var page = await PageAsync(client, token, query);
                page.RootElement.GetProperty("unit").ValueKind.ShouldBe(JsonValueKind.Null, query);
                RequestApi.NumbersOf(page).ShouldBeEmpty(query);
                page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0, query);
                page.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeFalse(query);
            }
        }
    }

    [Fact]
    public async Task WithoutAManagedUnit_AnInvalidFilter_IsStillAValidationError()
    {
        // spec 0016, AC-9 (R-7) and docs/security.md: the filter is validated before the unit is looked up, so a
        // user who manages no unit gets the same 400 as a unit manager, never an empty 200
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, outside) = await RequestApi.SignedInNamedAsync(host, client, "Finans Yöneticisi", "finans@test.local", UserAdminApi.Finance, "ItUnitManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { outside, admin })
        {
            using var status = await RequestApi.GetAsync(client, token, RequestApi.UnitPath + Query(status: "unknown"));
            status.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using var statusProblem = await RequestApi.JsonOf(status);
            var statusErrors = statusProblem.RootElement.GetProperty("errors");
            statusErrors.GetProperty("status").EnumerateArray().Select(m => m.GetString()).ShouldBe(["Geçerli bir seçim yapın."]);
            statusErrors.EnumerateObject().Select(e => e.Name).ShouldBe(["status"]);

            using var both = await RequestApi.GetAsync(client, token, RequestApi.UnitPath + "?page=0&status=unknown");
            both.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using var bothProblem = await RequestApi.JsonOf(both);
            bothProblem.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order()
                .ShouldBe(["page", "status"]);
        }
    }

    [Fact]
    public async Task WithoutViewUnit_AFilteredRequest_Is403()
    {
        // spec 0016, AC-8: the screen's permission is unchanged; a filter does not open it
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");

        foreach (var token in new[] { scene.Requester.Token, departmentManager, scene.Ayse.Token, systemStaff })
        {
            using var response = await RequestApi.GetAsync(
                client, token, RequestApi.UnitPath + Query(status: "forwardedToUnit", search: "Yazıcı"));
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Theory]
    [InlineData("status", "unknown", "Geçerli bir seçim yapın.")]
    [InlineData("status", "1", "Geçerli bir seçim yapın.")]
    [InlineData("status", "ForwardedToUnit", "Geçerli bir seçim yapın.")]
    [InlineData("search", "101a", "En fazla 100 karakter olabilir.")]
    [InlineData("search", "101ş", "En fazla 100 karakter olabilir.")]
    [InlineData("search", "nul", "Bu alanda kullanılamayan bir karakter var.")]
    public async Task AnUnknownStatus_OrA101CharacterSearch_IsATurkishValidationError(string field, string value, string message)
    {
        // spec 0016, AC-9 (R-7)
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var query = field == "status" ? Query(status: value)
            : value == "nul" ? "?search=ab%00cd"
            : Query(search: new string(value[^1], 101));

        using var response = await RequestApi.GetAsync(client, scene.Manager.Token, RequestApi.UnitPath + query);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString())
            .ShouldBe([message]);
    }

    [Fact]
    public async Task A100CharacterSearch_IsAccepted()
    {
        // spec 0016, AC-9: 100 characters, Turkish letters counted as one, are accepted
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var title = new string('ğ', 100);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token, title);

        using var turkish = await PageAsync(client, scene.Manager.Token, Query(search: $" {title} "));
        RequestApi.NumbersOf(turkish).ShouldBe([number]);
    }

    private static readonly (string Api, string Stored)[] AllStatusNames =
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

    /// <summary>A BT Yazılım request by the scene's requester, in <paramref name="stored"/>.</summary>
    private static async Task<string> UnitRequestAsync(
        HttpClient client, string connectionString, UnitScene scene, string title, string stored = "ForwardedToUnit")
    {
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token, title);
        if (stored != "ForwardedToUnit")
        {
            await RequestApi.SetStatusAsync(connectionString, number, stored);
        }

        return number;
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

        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }

    private static async Task<string> RawPageAsync(HttpClient client, string token, string query)
    {
        using var response = await RequestApi.GetAsync(client, token, RequestApi.UnitPath + query);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonDocument> PageAsync(HttpClient client, string token, string query)
    {
        using var response = await RequestApi.GetAsync(client, token, RequestApi.UnitPath + query);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await RequestApi.JsonOf(response);
    }
}
