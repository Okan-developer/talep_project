using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0010, AC-1 / AC-2 (R-1, R-3): "Birim Talepleri" — the managed unit's requests, and who gets none.
/// Spec 0016: its status filter and search. Spec 0017: its assignee filter and choices. Spec 0018: the staff's
/// forwarded view (R-2…R-4, R-6; StaffView_* and the role tests below).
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

        // the unit's staff open it since spec 0018 (R-2): StaffView_* below
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");
        foreach (var token in new[] { scene.Requester.Token, departmentManager })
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

        // the unit's staff open it since spec 0018 (R-2): StaffView_* below
        foreach (var token in new[] { scene.Requester.Token, departmentManager })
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

    [Fact]
    public async Task TheAssigneeChoices_AreTheActiveStaff_AndTheCurrentFormerAssignees_InTurkishOrder()
    {
        // spec 0017, AC-1 (R-2, G1): the unit's active staff (a manager holding the staff role too) and the people
        // currently assigned to one of the unit's requests who are no longer its active staff; nobody else
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var oya = await UserAdminApi.SeedNamedUserAsync(host, "Oya Ak", "oya@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var omer = await UserAdminApi.SeedNamedUserAsync(host, "Ömer Can", "omer@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var cem = await UserAdminApi.SeedNamedUserAsync(host, "Cem Demir", "cem@test.local", UserAdminApi.Finance, "SoftwareStaff");
        var cagla = await UserAdminApi.SeedNamedUserAsync(host, "Çağla Er", "cagla@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var ayseTwin = await UserAdminApi.SeedNamedUserAsync(host, UnitScene.AyseName, "aaa.ayse@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var staffManager = await UserAdminApi.SeedNamedUserAsync(
            host, "Nil Yönetici", "nil@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var passiveAssigned = await UserAdminApi.SeedNamedUserAsync(host, "Pınar Pasif", "pinar@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var passiveIdle = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Boşta", "bosta@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var moved = await UserAdminApi.SeedNamedUserAsync(
            host, "Gül Geçiş", "gul@test.local", RequestApi.ItSystem, "SoftwareStaff", "SystemStaff");
        var systemStaff = await UserAdminApi.SeedNamedUserAsync(host, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        await UserAdminApi.SeedNamedUserAsync(host, "Rolsüz Kişi", "rolsuz@test.local", RequestApi.ItSoftware);

        var passiveWork = await RequestApi.CreateAsync(client, scene.Requester.Token, "Pınar'ın işi");
        await RequestApi.SetAssigneeAsync(connectionString, passiveWork, passiveAssigned);
        var movedWork = await RequestApi.CreateAsync(client, scene.Requester.Token, "Gül'ün işi");
        await RequestApi.SetAssigneeAsync(connectionString, movedWork, moved);
        var systemWork = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);
        await RequestApi.SetAssigneeAsync(connectionString, systemWork, systemStaff); // another unit's request: no choice here
        await UserAdminApi.SetActiveDirectlyAsync(host, passiveAssigned, isActive: false);
        await UserAdminApi.SetActiveDirectlyAsync(host, passiveIdle, isActive: false);
        await RequestApi.RemoveRoleAsync(host, moved, "SoftwareStaff"); // G1: now BT Sistem staff only

        using var page = await PageAsync(client, scene.Manager.Token, "");

        var choices = ChoicesOf(page);
        choices.Select(c => c.Id).ShouldBe(
            [ayseTwin, scene.Ayse.Id, scene.Bora.Id, cem, cagla, moved, staffManager, oya, omer, passiveAssigned]);
        choices.Where(c => !c.CanAssign).Select(c => c.Id).ShouldBe([moved, passiveAssigned]);
        choices[0].Email.ShouldBe("aaa.ayse@test.local");
        choices[1].Email.ShouldBe("ayse@test.local");
        choices[1].FullName.ShouldBe(UnitScene.AyseName);

        using var systemPage = await PageAsync(client, scene.SystemManager.Token, "");
        ChoicesOf(systemPage).Select(c => (c.Id, c.CanAssign)).ShouldBe([(moved, true), (systemStaff, true)]);
    }

    [Fact]
    public async Task APerson_ListsOnlyTheirCurrentRequests_AndUnassigned_HasNoAssigneeInAnyStatus()
    {
        // spec 0017, AC-2 (R-3, S2, S3): the current assignee only, never one reassigned away; "unassigned" whatever
        // the status
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var ayses = await AssignedRequestAsync(client, connectionString, scene, "Ayşe'nin işi", scene.Ayse.Id);
        var reassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Önce Ayşe'nindi");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, reassigned, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, reassigned, scene.Bora.Id)).EnsureSuccessStatusCode();
        var waiting = await RequestApi.CreateAsync(client, scene.Requester.Token, "Bekleyen");
        var unassignedDone = await UnitRequestAsync(client, connectionString, scene, "Atanmadan kapandı", "Completed");

        using var ayse = await PageAsync(client, scene.Manager.Token, Query(assignee: scene.Ayse.Id.ToString()));
        using var bora = await PageAsync(client, scene.Manager.Token, Query(assignee: scene.Bora.Id.ToString()));
        using var none = await PageAsync(client, scene.Manager.Token, Query(assignee: "unassigned"));
        using var all = await PageAsync(client, scene.Manager.Token, "");

        RequestApi.NumbersOf(ayse).ShouldBe([ayses]);
        ayse.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
        RequestApi.NumbersOf(bora).ShouldBe([reassigned]);
        RequestApi.NumbersOf(none).ShouldBe([unassignedDone, waiting]);
        none.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("completed");
        RequestApi.NumbersOf(all).ShouldBe([unassignedDone, waiting, reassigned, ayses]);
    }

    [Fact]
    public async Task AFormerAssignee_IsAChoiceThatCannotBeAssigned_UntilTheirLastRequestMovesOn()
    {
        // spec 0017, AC-3 (R-2, G4): deactivated or without the unit's staff role, still assigned here: a choice that
        // lists their requests; once their last request is reassigned they are no choice, and asking for them matches
        // nothing, like a person who does not exist
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pınar Pasif", "pinar@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var roleless = await UserAdminApi.SeedNamedUserAsync(host, "Rıza Rolsüz", "riza@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var passiveWork = await AssignedRequestAsync(client, connectionString, scene, "Pınar'ın işi", passive);
        var rolelessWork = await AssignedRequestAsync(client, connectionString, scene, "Rıza'nın işi", roleless, "InProgress");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);
        await RequestApi.RemoveRoleAsync(host, roleless, "SoftwareStaff");

        using var before = await PageAsync(client, scene.Manager.Token, "");
        ChoicesOf(before).Select(c => (c.Id, c.CanAssign))
            .ShouldBe([(scene.Ayse.Id, true), (scene.Bora.Id, true), (passive, false), (roleless, false)]);
        using var passivePage = await PageAsync(client, scene.Manager.Token, Query(assignee: passive.ToString()));
        RequestApi.NumbersOf(passivePage).ShouldBe([passiveWork]);
        using var rolelessPage = await PageAsync(client, scene.Manager.Token, Query(assignee: roleless.ToString()));
        RequestApi.NumbersOf(rolelessPage).ShouldBe([rolelessWork]);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, passiveWork, scene.Bora.Id)).EnsureSuccessStatusCode();

        using var after = await PageAsync(client, scene.Manager.Token, "");
        ChoicesOf(after).Select(c => c.Id).ShouldBe([scene.Ayse.Id, scene.Bora.Id, roleless]);
        (await RawPageAsync(client, scene.Manager.Token, Query(assignee: passive.ToString())))
            .ShouldBe(await RawPageAsync(client, scene.Manager.Token, Query(assignee: Guid.NewGuid().ToString())));
    }

    [Fact]
    public async Task AssigneeStatusAndSearch_Together_AndTheFilteredPages()
    {
        // spec 0017, AC-4 (R-4): the three apply together; the result is newest first, 20 a page
        var connectionString = await postgres.CreateDatabaseAsync();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(connectionString, time: time);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var printers = new List<string>();
        for (var i = 1; i <= 21; i++)
        {
            printers.Add(await AssignedRequestAsync(client, connectionString, scene, $"Yazıcı {i}", scene.Ayse.Id));
            time.Advance(TimeSpan.FromSeconds(10)); // a distinct creation time each, well inside the token's 15 minutes
        }

        var borasPrinter = await AssignedRequestAsync(client, connectionString, scene, "Yazıcı Bora", scene.Bora.Id); // not the assignee
        var aysesScreen = await AssignedRequestAsync(client, connectionString, scene, "Ekran titriyor", scene.Ayse.Id); // not the search
        var aysesDone = await AssignedRequestAsync(client, connectionString, scene, "Yazıcı bitti", scene.Ayse.Id, "Completed"); // not the status
        var all = Query(status: "assigned", search: "yazıcı", assignee: scene.Ayse.Id.ToString());

        using var first = await PageAsync(client, scene.Manager.Token, all);
        using var second = await PageAsync(client, scene.Manager.Token, all + "&page=2");

        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        RequestApi.NumbersOf(first).ShouldBe(printers.AsEnumerable().Reverse().Take(20));
        RequestApi.NumbersOf(second).ShouldBe([printers[0]]);
        RequestApi.NumbersOf(first).ShouldNotContain(n => n == borasPrinter || n == aysesScreen || n == aysesDone);

        using var noMatch = await PageAsync(client, scene.Manager.Token, Query(status: "closed", assignee: "unassigned"));
        noMatch.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        noMatch.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeTrue();
        using var emptyUnit = await PageAsync(client, scene.SystemManager.Token, Query(assignee: "unassigned"));
        emptyUnit.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeFalse();

        // VERIFY 0017 round 1, F-2: the assignee alone, without a match, is "no match", not "nothing in the unit"
        // (every request here has an assignee)
        using var onlyTheAssignee = await PageAsync(client, scene.Manager.Token, Query(assignee: "unassigned"));
        onlyTheAssignee.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        onlyTheAssignee.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task AnotherUnitsStaff_OrAnUnrelatedPerson_GivesTheSameEmptyResult_AsANonexistentPerson()
    {
        // spec 0017, AC-7 (R-7, BR-17): a person with nothing in the unit — the other unit's staff, the requester,
        // the manager themselves, also with the manager's own request to the other unit — leaks nothing: the raw
        // body equals the one for an id of nobody, in every status and search
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var sena = await UserAdminApi.SeedNamedUserAsync(host, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        await AssignedRequestAsync(client, connectionString, scene, "Birimin Zeta işi", scene.Ayse.Id);
        var other = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Gizli Zeta sunucusu");
        await RequestApi.SetAssigneeAsync(connectionString, other, sena);
        var managersOwn = await RequestApi.CreateSystemAsync(client, scene.Manager.Token, "Yöneticinin Zeta sunucusu");
        await RequestApi.SetAssigneeAsync(connectionString, managersOwn, sena);
        var nobody = Guid.NewGuid().ToString();

        foreach (var status in new string?[] { null, "forwardedToUnit", "assigned" })
        {
            foreach (var search in new string?[] { null, "Zeta", other, managersOwn })
            {
                var because = $"status={status}, search={search}";
                var nonexistent = await RawPageAsync(client, scene.Manager.Token, Query(status, search, nobody));
                foreach (var person in new[] { sena, scene.Requester.Id, scene.Manager.Id, scene.SystemManager.Id })
                {
                    (await RawPageAsync(client, scene.Manager.Token, Query(status, search, person.ToString())))
                        .ShouldBe(nonexistent, because);
                }
            }
        }

        using var page = await PageAsync(client, scene.Manager.Token, Query(assignee: sena.ToString()));
        RequestApi.NumbersOf(page).ShouldBeEmpty();
        ChoicesOf(page).Select(c => c.Id).ShouldBe([scene.Ayse.Id, scene.Bora.Id]);
    }

    [Fact]
    public async Task TheOtherUnitsRequests_AreInNoAssigneeCombination_AndTheChoicesFollowADepartmentChange()
    {
        // spec 0017, AC-7: no assignee, status and search combination reaches the other unit's requests — assigned
        // or not, opened by the requester or by the manager; the unit's own shows exactly where all three match; the
        // choices are the same whatever is asked for; after a department change the former unit's people and requests
        // are in no combination
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var sena = await UserAdminApi.SeedNamedUserAsync(host, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var hidden = new List<string>();
        foreach (var (_, stored) in AllStatusNames)
        {
            foreach (var token in new[] { scene.Requester.Token, scene.Manager.Token })
            {
                foreach (var assignee in new Guid?[] { null, sena, scene.Ayse.Id })
                {
                    var number = await RequestApi.CreateSystemAsync(client, token, "Zeta sunucu talebi");
                    await RequestApi.SetStatusAsync(connectionString, number, stored);
                    await RequestApi.SetAssigneeAsync(connectionString, number, assignee);
                    hidden.Add(number);
                }
            }
        }

        var own = await AssignedRequestAsync(client, connectionString, scene, "Zeta yazılım işi", scene.Ayse.Id, "InProgress");
        var waiting = await RequestApi.CreateAsync(client, scene.Requester.Token, "Bekleyen yazılım işi");

        using var unfiltered = await PageAsync(client, scene.Manager.Token, "");
        var choices = ChoicesOf(unfiltered);
        choices.Select(c => c.Id).ShouldBe([scene.Ayse.Id, scene.Bora.Id]);
        var assignees = new[] { null, "unassigned", scene.Ayse.Id.ToString(), scene.Bora.Id.ToString(), sena.ToString() };
        foreach (var assignee in assignees)
        {
            foreach (var status in new string?[] { null, "forwardedToUnit", "inProgress", "closed" })
            {
                foreach (var search in new string?[] { null, "Zeta", "sunucu", hidden[0] })
                {
                    var ownMatches = assignee is null || assignee == scene.Ayse.Id.ToString();
                    ownMatches &= status is null or "inProgress";
                    ownMatches &= search is null or "Zeta";
                    var waitingMatches = (assignee is null or "unassigned") && (status is null or "forwardedToUnit") && search is null;
                    var expected = new List<string>();
                    if (waitingMatches)
                    {
                        expected.Add(waiting);
                    }

                    if (ownMatches)
                    {
                        expected.Add(own);
                    }

                    var because = $"assignee={assignee}, status={status}, search={search}";
                    using var page = await PageAsync(client, scene.Manager.Token, Query(status, search, assignee));
                    RequestApi.NumbersOf(page).ShouldNotContain(n => hidden.Contains(n), because);
                    RequestApi.NumbersOf(page).ShouldBe(expected.ToArray(), because);
                    page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(expected.Count, because);
                    ChoicesOf(page).ShouldBe(choices, because);
                }
            }
        }

        await host.MoveToDepartmentAsync(scene.Manager.Id, RequestApi.ItSystem);
        foreach (var assignee in new string?[] { null, scene.Ayse.Id.ToString() })
        {
            foreach (var search in new string?[] { null, own })
            {
                using var page = await PageAsync(client, scene.Manager.Token, Query(search: search, assignee: assignee));
                RequestApi.NumbersOf(page).ShouldNotContain(own, $"assignee={assignee}, search={search}");
                RequestApi.NumbersOf(page).ShouldNotContain(waiting, $"assignee={assignee}, search={search}");
                page.RootElement.GetProperty("unit").GetString().ShouldBe("system");
            }
        }

        using var nowSystem = await PageAsync(client, scene.Manager.Token, "");
        ChoicesOf(nowSystem).Select(c => (c.Id, c.CanAssign)).ShouldBe([(scene.Ayse.Id, false), (sena, true)]); // Ayşe holds BT Sistem requests here
    }

    [Fact]
    public async Task WithoutAManagedUnit_AnAssigneeFilter_GetsNoUnitNoRequestAndNoChoice()
    {
        // spec 0017, AC-6 and AC-7: a manager outside the IT departments and the admin manage no unit, filtered too
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await AssignedRequestAsync(client, connectionString, scene, "Ayşe'nin işi", scene.Ayse.Id);
        await RequestApi.CreateAsync(client, scene.Requester.Token, "Bekleyen");
        var (_, outside) = await RequestApi.SignedInNamedAsync(host, client, "Finans Yöneticisi", "finans@test.local", UserAdminApi.Finance, "ItUnitManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { outside, admin })
        {
            foreach (var query in new[] { "", Query(assignee: "unassigned"), Query(assignee: scene.Ayse.Id.ToString()) })
            {
                using var page = await PageAsync(client, token, query);
                page.RootElement.GetProperty("unit").ValueKind.ShouldBe(JsonValueKind.Null, query);
                RequestApi.NumbersOf(page).ShouldBeEmpty(query);
                page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0, query);
                ChoicesOf(page).ShouldBeEmpty(query);
            }
        }
    }

    [Fact]
    public async Task WithoutViewUnit_AnAssigneeFilter_Is403()
    {
        // spec 0017, AC-7: the screen's permission is unchanged; the assignee filter does not open it
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");

        // the unit's staff open it since spec 0018 (R-2): StaffView_* below
        foreach (var token in new[] { scene.Requester.Token, departmentManager })
        {
            foreach (var assignee in new[] { "unassigned", scene.Ayse.Id.ToString(), "bozuk" })
            {
                using var response = await RequestApi.GetAsync(client, token, RequestApi.UnitPath + Query(assignee: assignee));
                response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, assignee);
            }
        }
    }

    [Theory]
    [InlineData("bozuk")]
    [InlineData("Unassigned")]
    [InlineData(" unassigned")]
    [InlineData("0")]
    [InlineData("019aa0000000700080000000000000a1")]
    [InlineData("{019aa000-0000-7000-8000-0000000000a1}")]
    [InlineData("019aa000-0000-7000-8000-0000000000a")]
    public async Task AMalformedAssignee_IsATurkishValidationError_AlsoWithoutAManagedUnit(string value)
    {
        // spec 0017, AC-8 (R-8): only "unassigned" or a user id; refused before the unit is looked up
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { scene.Manager.Token, admin })
        {
            using var response = await RequestApi.GetAsync(client, token, RequestApi.UnitPath + Query(assignee: value));
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using var problem = await RequestApi.JsonOf(response);
            var errors = problem.RootElement.GetProperty("errors");
            errors.GetProperty("assignee").EnumerateArray().Select(m => m.GetString()).ShouldBe(["Geçerli bir seçim yapın."]);
            errors.EnumerateObject().Select(e => e.Name).ShouldBe(["assignee"]);
        }

        using var all = await RequestApi.GetAsync(
            client, scene.Manager.Token, RequestApi.UnitPath + "?page=0&status=unknown&assignee=" + Uri.EscapeDataString(value));
        using var allProblem = await RequestApi.JsonOf(all);
        allProblem.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order()
            .ShouldBe(["assignee", "page", "status"]);
    }

    [Fact]
    public async Task UnassignedAndEveryWellFormedId_AreAccepted()
    {
        // spec 0017, AC-8: "unassigned" and an id in any letter case, also of nobody, are not an error
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        foreach (var value in new[] { "", "unassigned", scene.Ayse.Id.ToString(), scene.Ayse.Id.ToString().ToUpperInvariant(), Guid.Empty.ToString() })
        {
            using var response = await RequestApi.GetAsync(client, scene.Manager.Token, RequestApi.UnitPath + "?assignee=" + value);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, value);
        }
    }

    [Fact]
    public async Task Staff_SeeOnlyTheirUnitsForwardedUnassignedRequests()
    {
        // spec 0018, AC-1: the unit's forwarded, unassigned requests, newest first; nothing else of the unit or the other
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var older = await UnitRequestAsync(client, connectionString, scene, "Bekleyen eski");
        var assigned = await UnitRequestAsync(client, connectionString, scene, "Atanmış");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, assigned, scene.Bora.Id)).EnsureSuccessStatusCode();
        var inProgress = await AssignedRequestAsync(client, connectionString, scene, "İşlemde", scene.Ayse.Id, "InProgress");
        var completed = await AssignedRequestAsync(client, connectionString, scene, "Tamamlanmış", scene.Ayse.Id, "Completed");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);
        var newer = await UnitRequestAsync(client, connectionString, scene, "Bekleyen yeni");

        foreach (var token in new[] { scene.Ayse.Token, scene.Bora.Token })
        {
            using var page = await PageAsync(client, token, "");
            page.RootElement.GetProperty("scope").GetString().ShouldBe("forwarded");
            page.RootElement.GetProperty("unit").ValueKind.ShouldBe(JsonValueKind.Null);
            RequestApi.NumbersOf(page).ShouldBe([newer, older]);
            page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
            page.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeTrue();
            page.RootElement.GetProperty("assignees").GetArrayLength().ShouldBe(0);
            page.RootElement.GetProperty("items")[0].GetProperty("assigneeName").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        using var systems = await PageAsync(client, systemStaff, "");
        RequestApi.NumbersOf(systems).ShouldBe([system]);

        using var managed = await PageAsync(client, scene.Manager.Token, "");
        managed.RootElement.GetProperty("scope").GetString().ShouldBe("managed");
        RequestApi.NumbersOf(managed).ShouldBe([newer, completed, inProgress, assigned, older]);
    }

    [Fact]
    public async Task Staff_Paging21()
    {
        // spec 0018, AC-1: 20 a page; one assigned leaves exactly 20 and no second page
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var oldest = await RequestApi.CreateAsync(client, scene.Requester.Token, "En eski");
        for (var i = 0; i < 20; i++)
        {
            await RequestApi.CreateAsync(client, scene.Requester.Token, $"Talep {i}");
        }

        using var first = await PageAsync(client, scene.Ayse.Token, "");
        using var second = await PageAsync(client, scene.Ayse.Token, "?page=2");
        first.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        RequestApi.NumbersOf(second).ShouldBe([oldest]);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, oldest, scene.Bora.Id)).EnsureSuccessStatusCode();
        using var twenty = await PageAsync(client, scene.Ayse.Token, "");
        using var none = await PageAsync(client, scene.Ayse.Token, "?page=2");
        twenty.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
        none.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Staff_SearchApplies_StatusAndAssigneeIgnored()
    {
        // spec 0018, AC-2 / AC-6 (G3): the search narrows as in 0016; a status or an assignee changes nothing
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var printer = await UnitRequestAsync(client, connectionString, scene, "Yazıcı İSTANBUL");
        var screen = await UnitRequestAsync(client, connectionString, scene, "Ekran titriyor");

        using (var byTitle = await PageAsync(client, scene.Ayse.Token, Query(search: "  istanbul ")))
        {
            RequestApi.NumbersOf(byTitle).ShouldBe([printer]);
            byTitle.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
        }

        using (var byNumber = await PageAsync(client, scene.Ayse.Token, Query(search: screen[^6..])))
        {
            RequestApi.NumbersOf(byNumber).ShouldBe([screen]);
        }

        var unfiltered = await RawPageAsync(client, scene.Ayse.Token, "");
        foreach (var (api, _) in AllStatusNames)
        {
            (await RawPageAsync(client, scene.Ayse.Token, Query(status: api))).ShouldBe(unfiltered, api);
        }

        foreach (var assignee in new[] { "unassigned", scene.Ayse.Id.ToString(), scene.Bora.Id.ToString() })
        {
            (await RawPageAsync(client, scene.Ayse.Token, Query(assignee: assignee))).ShouldBe(unfiltered, assignee);
        }

        // validated the same way: a malformed value is still a field error (plan 0018, Risk 5)
        foreach (var query in new[] { Query(status: "unknown"), Query(assignee: "bozuk"), Query(search: new string('a', 101)) })
        {
            using var invalid = await RequestApi.GetAsync(client, scene.Ayse.Token, RequestApi.UnitPath + query);
            invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest, query);
        }
    }

    [Fact]
    public async Task Staff_NothingForwarded_HasAnyInUnitFalse()
    {
        // spec 0018, AC-3: "nothing waits" and "no match" differ by whether anything waits at all
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        using (var empty = await PageAsync(client, scene.Ayse.Token, ""))
        {
            empty.RootElement.GetProperty("scope").GetString().ShouldBe("forwarded");
            empty.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeFalse();
        }

        // the unit's requests that do not wait (assigned, in progress) do not count
        await AssignedRequestAsync(client, connectionString, scene, "Atanmış", scene.Bora.Id);
        await UnitRequestAsync(client, connectionString, scene, "İşlemde", "InProgress");
        using (var stillEmpty = await PageAsync(client, scene.Ayse.Token, Query(search: "Atanmış")))
        {
            stillEmpty.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeFalse();
        }

        await UnitRequestAsync(client, connectionString, scene, "Bekleyen");
        using var noMatch = await PageAsync(client, scene.Ayse.Token, Query(search: "yok böyle bir şey"));
        noMatch.RootElement.GetProperty("hasAnyInUnit").GetBoolean().ShouldBeTrue();
        noMatch.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task Staff_OtherUnitAndOutOfScope_NeverReturned()
    {
        // spec 0018, AC-6: no search, status or assignee reaches a request outside the view, and its number or title
        // answers like a term that matches nothing
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var hidden = new[]
        {
            await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Sunucu gizli"),
            await AssignedRequestAsync(client, connectionString, scene, "Atanmış gizli", scene.Bora.Id),
            await UnitRequestAsync(client, connectionString, scene, "Durum gizli", "Cancelled"),
        };
        var titles = new[] { "Sunucu gizli", "Atanmış gizli", "Durum gizli" };

        var nothing = await RawPageAsync(client, scene.Ayse.Token, Query(search: "hiçbir talepte geçmeyen"));
        foreach (var term in hidden.Concat(titles))
        {
            (await RawPageAsync(client, scene.Ayse.Token, Query(search: term))).ShouldBe(nothing, term);
        }

        foreach (var (api, _) in AllStatusNames)
        {
            foreach (var assignee in new[] { null, "unassigned", scene.Bora.Id.ToString() })
            {
                using var page = await PageAsync(client, scene.Ayse.Token, Query(status: api, assignee: assignee));
                RequestApi.NumbersOf(page).ShouldBeEmpty();
            }
        }
    }

    [Fact]
    public async Task DualStaff_SeeBothUnits()
    {
        // spec 0018, AC-8 (G4): staff of both units see both units' forwarded requests in one list
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, both) = await RequestApi.SignedInNamedAsync(
            host, client, "Çift Rol", "cift@test.local", RequestApi.ItSystem, "SoftwareStaff", "SystemStaff");
        var software = await UnitRequestAsync(client, connectionString, scene, "Yazılım bekleyen");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);

        using var page = await PageAsync(client, both, "");
        page.RootElement.GetProperty("scope").GetString().ShouldBe("forwarded");
        RequestApi.NumbersOf(page).ShouldBe([system, software]);
    }

    [Fact]
    public async Task ManagerAndStaff_KeepManagerView()
    {
        // spec 0018, AC-8 (G5): a manager who is also the other unit's staff keeps the manager's view; the other unit's
        // forwarded request is not listed, its detail is theirs to see
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, managerAndStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Yönetici Personel", "yp@test.local", RequestApi.ItSoftware, "ItUnitManager", "SystemStaff");
        var assigned = await AssignedRequestAsync(client, connectionString, scene, "Atanmış", scene.Bora.Id);
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);

        using var page = await PageAsync(client, managerAndStaff, "");
        page.RootElement.GetProperty("scope").GetString().ShouldBe("managed");
        page.RootElement.GetProperty("unit").GetString().ShouldBe("software");
        RequestApi.NumbersOf(page).ShouldBe([assigned]);
        (await RequestApi.GetAsync(client, managerAndStaff, $"{RequestApi.RequestsPath}/{system}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_StillNoUnit()
    {
        // spec 0018, AC-8: neither manager nor staff of a unit — no view, as in spec 0010 AC-2
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);
        var (_, outside) = await RequestApi.SignedInNamedAsync(host, client, "Finans Yöneticisi", "finans@test.local", UserAdminApi.Finance, "ItUnitManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { outside, admin })
        {
            using var page = await PageAsync(client, token, "");
            page.RootElement.GetProperty("scope").ValueKind.ShouldBe(JsonValueKind.Null);
            page.RootElement.GetProperty("unit").ValueKind.ShouldBe(JsonValueKind.Null);
            RequestApi.NumbersOf(page).ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Staff_Deactivated_Or_RoleRemoved_ListEmpty()
    {
        // spec 0018, AC-7 (G6): the still valid session opens the screen and lists nothing
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await UnitRequestAsync(client, connectionString, scene, "Bekleyen");

        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");
        await UserAdminApi.SetActiveDirectlyAsync(host, scene.Bora.Id, isActive: false);

        foreach (var token in new[] { scene.Ayse.Token, scene.Bora.Token })
        {
            using var page = await PageAsync(client, token, "");
            page.RootElement.GetProperty("scope").ValueKind.ShouldBe(JsonValueKind.Null);
            RequestApi.NumbersOf(page).ShouldBeEmpty();
            page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        }
    }

    [Fact]
    public async Task Staff_RoleGranted_ListAfterNewSession()
    {
        // spec 0018, AC-7: the role given later opens the screen with the next session
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var waiting = await UnitRequestAsync(client, connectionString, scene, "Bekleyen");
        var (deniz, before) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Yeni", "deniz@test.local", RequestApi.ItSoftware, "Requester");
        (await RequestApi.GetAsync(client, before, RequestApi.UnitPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await users.FindByIdAsync(deniz.ToString());
            user.ShouldNotBeNull();
            (await users.AddToRoleAsync(user, "SoftwareStaff")).Succeeded.ShouldBeTrue();
        }

        var (after, _) = await AuthClient.SignInAsync(client, "deniz@test.local");
        using var page = await PageAsync(client, after, "");
        RequestApi.NumbersOf(page).ShouldBe([waiting]);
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

    /// <summary>A BT Yazılım request by the scene's requester, assigned to <paramref name="assignee"/>, in <paramref name="stored"/>.</summary>
    private static async Task<string> AssignedRequestAsync(
        HttpClient client, string connectionString, UnitScene scene, string title, Guid assignee, string stored = "Assigned")
    {
        var number = await UnitRequestAsync(client, connectionString, scene, title, stored);
        await RequestApi.SetAssigneeAsync(connectionString, number, assignee);
        return number;
    }

    private static List<Choice> ChoicesOf(JsonDocument page) =>
        page.RootElement.GetProperty("assignees").EnumerateArray()
            .Select(c => new Choice(
                c.GetProperty("id").GetGuid(),
                c.GetProperty("fullName").GetString()!,
                c.GetProperty("email").GetString()!,
                c.GetProperty("canAssign").GetBoolean()))
            .ToList();

    private sealed record Choice(Guid Id, string FullName, string Email, bool CanAssign);

    private static string Query(string? status = null, string? search = null, string? assignee = null)
    {
        var parts = new List<string>();
        if (assignee is not null)
        {
            parts.Add($"assignee={Uri.EscapeDataString(assignee)}");
        }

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
