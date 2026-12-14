using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0011, AC-1 / AC-2 (R-1): "Bana Atanan İşler" — the requests assigned to the user now, and who gets none.
/// Spec 0013: its status filter and search.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AssignedToMeTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheStaffMember_SeesTheirAssignedRequests_InEveryStatus_NewestFirst_AndNoOneElses()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        var first = await RequestApi.CreateAsync(client, scene.Requester.Token, "Birinci");
        var borasOwn = await RequestApi.CreateAsync(client, scene.Requester.Token, "Bora'nın");
        var unassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanmamış");
        var completed = await RequestApi.CreateAsync(client, scene.Requester.Token, "Tamamlanan");
        foreach (var number in new[] { first, completed })
        {
            (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        }

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, borasOwn, scene.Bora.Id)).EnsureSuccessStatusCode();
        await RequestApi.SetStatusAsync(connectionString, completed, "Completed");

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);

        RequestApi.NumbersOf(page).ShouldBe([completed, first]);
        RequestApi.NumbersOf(page).ShouldNotContain(unassigned);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("completed");
        var row = page.RootElement.GetProperty("items")[1];
        row.GetProperty("title").GetString().ShouldBe("Birinci");
        row.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        row.GetProperty("requesterName").GetString().ShouldBe(UnitScene.RequesterName);
        row.GetProperty("priority").GetString().ShouldBe("high");
        row.GetProperty("status").GetString().ShouldBe("assigned");
        row.TryGetProperty("createdAt", out _).ShouldBeTrue();
        row.TryGetProperty("assigneeName", out _).ShouldBeFalse();

        using var borasPage = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Bora.Token);
        RequestApi.NumbersOf(borasPage).ShouldBe([borasOwn]);
    }

    [Fact]
    public async Task TwentyOneRequests_LeaveOneOnTheSecondPage()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var oldest = await RequestApi.CreateAsync(client, scene.Requester.Token, "En eski");
        await RequestApi.SetAssigneeAsync(connectionString, oldest, scene.Ayse.Id);
        await RequestApi.SetStatusAsync(connectionString, oldest, "Assigned");
        for (var i = 0; i < 20; i++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Talep {i}");
            await RequestApi.SetAssigneeAsync(connectionString, number, scene.Ayse.Id);
            await RequestApi.SetStatusAsync(connectionString, number, "Assigned");
        }

        using var second = await UserAdminApi.GetJsonAsync(client, $"{RequestApi.AssignedPath}?page=2", scene.Ayse.Token);
        RequestApi.NumbersOf(second).ShouldBe([oldest]);
        second.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        second.RootElement.GetProperty("page").GetInt32().ShouldBe(2);

        using var invalid = await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.AssignedPath}?page=0");
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AReassignedRequest_LeavesTheFormerAssigneesList_AndJoinsTheNewOnes()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();

        using var ayses = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);
        RequestApi.NumbersOf(ayses).ShouldBeEmpty();
        using var boras = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Bora.Token);
        RequestApi.NumbersOf(boras).ShouldBe([number]);
    }

    [Fact]
    public async Task NoAssignedRequest_IsAnEmptyPage_ForStaff_AndForAManagerWithoutTheStaffRole()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);

        foreach (var token in new[] { scene.Ayse.Token, scene.Manager.Token })
        {
            using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, token);
            RequestApi.NumbersOf(page).ShouldBeEmpty();
            page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        }
    }

    [Fact]
    public async Task RolesWithoutTheAssignmentsPermission_AreForbidden()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");

        foreach (var token in new[] { scene.Requester.Token, admin, departmentManager })
        {
            using var response = await RequestApi.GetAsync(client, token, RequestApi.AssignedPath);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var anonymous = await client.GetAsync(RequestApi.AssignedPath, TestContext.Current.CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AStaffMemberWhoLostTheStaffRole_NoLongerListsTheUnitsRequests()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");

        // the token still carries the permission (up to 15 minutes; plan 0010, Risk 3); the list does not show the request
        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);
        RequestApi.NumbersOf(page).ShouldBeEmpty();
    }

    // ---- Spec 0013: the status filter and the search (R-1…R-7) ----

    /// <summary>Spec 0013, R-1: the statuses an assigned request can be in, as the API names and the database stores them.</summary>
    public static TheoryData<string, string> AssignedStatuses => new()
    {
        { "assigned", "Assigned" },
        { "inProgress", "InProgress" },
        { "awaitingInformation", "AwaitingInformation" },
        { "completed", "Completed" },
        { "closed", "Closed" },
    };

    [Theory]
    [MemberData(nameof(AssignedStatuses))]
    public async Task AStatus_ListsOnlyAssignedRequestsInThatStatus(string status, string stored)
    {
        // spec 0013, AC-1: each of the 5 statuses filters; those not reachable today are test data (Constraints)
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var target = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Hedef talep", stored);
        await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Diğer talep", stored == "Closed" ? "Completed" : "Closed");

        using var page = await PageAsync(client, scene.Ayse.Token, Query(status: status));

        RequestApi.NumbersOf(page).ShouldBe([target]);
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe(status);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task TheSearch_FindsByNumberOrTitle_NotByDescriptionOrRequester()
    {
        // spec 0013, AC-2: a part of the Talep No or of the title finds; the description and the requester's name do not
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var printer = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Yazıcı çalışmıyor");
        var screen = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Ekran titriyor");

        using var byNumber = await PageAsync(client, scene.Ayse.Token, Query(search: screen[^6..]));
        using var byTitle = await PageAsync(client, scene.Ayse.Token, Query(search: "çalışmı"));
        using var byDescription = await PageAsync(client, scene.Ayse.Token, Query(search: "kağıt sıkıştırıyor")); // ValidBody's description
        using var byRequester = await PageAsync(client, scene.Ayse.Token, Query(search: "Rana"));

        RequestApi.NumbersOf(byNumber).ShouldBe([screen]);
        RequestApi.NumbersOf(byTitle).ShouldBe([printer]);
        RequestApi.NumbersOf(byDescription).ShouldBeEmpty();
        RequestApi.NumbersOf(byRequester).ShouldBeEmpty();
    }

    [Fact]
    public async Task WildcardCharacters_MatchAsTyped()
    {
        // spec 0013, AC-2: "%" and "_" have no wildcard meaning
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var percent = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Disk %90 dolu");
        var underscore = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Dosya_adı hatası");
        await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Sıradan bir talep");

        using var byPercent = await PageAsync(client, scene.Ayse.Token, Query(search: "%"));
        using var byUnderscore = await PageAsync(client, scene.Ayse.Token, Query(search: "_"));
        using var byPattern = await PageAsync(client, scene.Ayse.Token, Query(search: "D_sk"));

        RequestApi.NumbersOf(byPercent).ShouldBe([percent]);
        RequestApi.NumbersOf(byUnderscore).ShouldBe([underscore]);
        RequestApi.NumbersOf(byPattern).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheSearch_IsTurkishCaseInsensitive_AndTrimmed()
    {
        // spec 0013, AC-3: "i" with "İ", "ı" with "I" match; "i" with "I" does not; spaces around are ignored
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var istanbul = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "İSTANBUL ofisi yazıcısı");
        var light = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "IŞIK arızası");
        var river = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "IRMAK projesi");

        using var lowerDotted = await PageAsync(client, scene.Ayse.Token, Query(search: "istanbul"));
        using var lowerDotless = await PageAsync(client, scene.Ayse.Token, Query(search: "ışık"));
        using var dottedForDotless = await PageAsync(client, scene.Ayse.Token, Query(search: "irmak"));
        using var prefix = await PageAsync(client, scene.Ayse.Token, Query(search: "tlp-"));
        using var padded = await PageAsync(client, scene.Ayse.Token, Query(search: "  ışık  "));
        using var blank = await PageAsync(client, scene.Ayse.Token, Query(search: "   "));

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
        // spec 0013, AC-4: both apply; the filtered result is newest first, 20 a page
        var connectionString = await postgres.CreateDatabaseAsync();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(connectionString, time: time);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var printers = new List<string>();
        for (var i = 1; i <= 22; i++)
        {
            printers.Add(await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, $"Yazıcı {i}", "InProgress"));
            time.Advance(TimeSpan.FromSeconds(10)); // a distinct creation time each, well inside the token's 15 minutes
        }

        var screen = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Ekran titriyor", "InProgress"); // the status, not the search
        await RequestApi.SetStatusAsync(connectionString, printers[^1], "Completed"); // the search, not the status
        var both = Query(status: "inProgress", search: "yazıcı");

        using var first = await PageAsync(client, scene.Ayse.Token, both);
        using var second = await PageAsync(client, scene.Ayse.Token, both + "&page=2");

        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        RequestApi.NumbersOf(first).ShouldBe(printers.Take(21).Reverse().Take(20));
        RequestApi.NumbersOf(second).ShouldBe([printers[0]]);
        RequestApi.NumbersOf(first).ShouldNotContain(screen);

        await RequestApi.SetStatusAsync(connectionString, printers[0], "Completed");
        using var exactlyTwenty = await PageAsync(client, scene.Ayse.Token, both);
        using var noSecond = await PageAsync(client, scene.Ayse.Token, both + "&page=2");

        exactlyTwenty.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
        exactlyTwenty.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        noSecond.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task HasAnyAssigned_IsTheUsersOwn_Unfiltered()
    {
        // spec 0013, AC-7: "no match" and "nothing assigned" differ, and only the user's own assigned requests count
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Ayşe'nin işi");

        using var noMatch = await PageAsync(client, scene.Ayse.Token, Query(status: "closed", search: "eşleşmeyen"));
        using var allOfThem = await PageAsync(client, scene.Ayse.Token, "");
        using var nothingAssigned = await PageAsync(client, scene.Bora.Token, Query(search: "Ayşe"));
        using var nothingAtAll = await PageAsync(client, scene.Bora.Token, "");
        using var managerOnly = await PageAsync(client, scene.Manager.Token, Query(status: "assigned"));

        noMatch.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        noMatch.RootElement.GetProperty("hasAnyAssigned").GetBoolean().ShouldBeTrue();
        allOfThem.RootElement.GetProperty("hasAnyAssigned").GetBoolean().ShouldBeTrue();
        nothingAssigned.RootElement.GetProperty("hasAnyAssigned").GetBoolean().ShouldBeFalse();
        nothingAtAll.RootElement.GetProperty("hasAnyAssigned").GetBoolean().ShouldBeFalse();
        managerOnly.RootElement.GetProperty("hasAnyAssigned").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task AnotherAssigneesNumberOrTitle_GivesTheSameEmptyResult_AsANonexistentTerm()
    {
        // spec 0013, AC-8 (R-6, BR-17): another assignee's or an unassigned request does not show, and its existence does not leak
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Benim işim");
        var boras = await AssignedAsync(client, connectionString, scene, scene.Bora.Id, "Gizli Zeta projesi");
        var unassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanmamış Omega işi");

        var nonexistent = await RawPageAsync(client, scene.Ayse.Token, Query(search: "Qwxyz bulunmaz"));
        (await RawPageAsync(client, scene.Ayse.Token, Query(search: boras))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Ayse.Token, Query(search: "Zeta"))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Ayse.Token, Query(search: unassigned))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Ayse.Token, Query(search: "Omega"))).ShouldBe(nonexistent);
        (await RawPageAsync(client, scene.Ayse.Token, Query(status: "assigned", search: boras)))
            .ShouldBe(await RawPageAsync(client, scene.Ayse.Token, Query(status: "assigned", search: "Qwxyz bulunmaz")));
    }

    [Fact]
    public async Task AReassignedOrRoleRemovedRequest_IsInNoCombination()
    {
        // spec 0013, AC-8: no status and search combination reaches a request reassigned away, another's, an
        // unassigned one, or — once the staff role is gone — the former unit's
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var reassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Zeta yeniden atanan");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, reassigned, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, reassigned, scene.Bora.Id)).EnsureSuccessStatusCode();
        var hidden = new List<string> { reassigned };
        foreach (var (_, stored) in AllStatusNames)
        {
            hidden.Add(await AssignedAsync(client, connectionString, scene, scene.Bora.Id, "Zeta Bora'nın", stored));
        }

        hidden.Add(await RequestApi.CreateAsync(client, scene.Requester.Token, "Zeta atanmamış"));
        var lost = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, "Zeta Ayşe'nin", "InProgress");

        string?[] searches = [null, "Zeta", "tlp", reassigned, "%", "_"];
        foreach (var status in AllStatusNames.Select(s => (string?)s.Api).Prepend(null))
        {
            foreach (var search in searches)
            {
                using var page = await PageAsync(client, scene.Ayse.Token, Query(status, search));
                RequestApi.NumbersOf(page).ShouldNotContain(n => hidden.Contains(n), $"status={status}, search={search}");
            }
        }

        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");
        foreach (var status in new string?[] { null, "inProgress" })
        {
            foreach (var search in new string?[] { null, "Zeta", lost })
            {
                // the token still carries the permission (plan 0010, Risk 3); the visibility does not
                using var page = await PageAsync(client, scene.Ayse.Token, Query(status, search));
                RequestApi.NumbersOf(page).ShouldBeEmpty($"status={status}, search={search}");
            }
        }
    }

    [Fact]
    public async Task AUserWhoSeesMore_StillFindsOnlyTheirOwnAssigned_InEveryCombination()
    {
        // spec 0013, AC-8 (R-6): the filter narrows what is assigned to the user, not what they may see — a staff
        // member's own request assigned to another, and a unit manager who is also staff, see more than they find here
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var requesterStaff = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Talep", "deniz@test.local", UserAdminApi.Accounting, "Requester", "SoftwareStaff");
        var managerStaff = await RequestApi.SignedInNamedAsync(
            host, client, "Kaan Yönetici", "kaan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");

        var hidden = new List<string>();
        foreach (var (_, stored) in AllStatusNames)
        {
            // Deniz opened it (so Deniz sees it), it is BT Yazılım (so Kaan sees it), and it is Bora's
            var number = await RequestApi.CreateAsync(client, requesterStaff.Token, "Zeta Bora'ya atanan");
            await RequestApi.SetAssigneeAsync(connectionString, number, scene.Bora.Id);
            await RequestApi.SetStatusAsync(connectionString, number, stored);
            hidden.Add(number);
        }

        foreach (var user in new[] { requesterStaff, managerStaff })
        {
            var own = await AssignedAsync(client, connectionString, scene, user.UserId, "Zeta kendi işi", "InProgress");
            using (var found = await PageAsync(client, user.Token, Query("inProgress", "Zeta")))
            {
                RequestApi.NumbersOf(found).ShouldBe([own]); // the filter works for this user at all
            }

            string?[] searches = [null, "Zeta", "Bora'ya", hidden[0], "tlp"];
            foreach (var status in AllStatusNames.Select(s => (string?)s.Api).Prepend(null))
            {
                foreach (var search in searches)
                {
                    // their own request shows exactly where its status and its title or number match, nothing else ever
                    var ownMatches = (status is null or "inProgress") && (search is null or "Zeta" or "tlp");
                    string[] expected = ownMatches ? [own] : [];
                    var because = $"{user.UserId}: status={status}, search={search}";
                    using var page = await PageAsync(client, user.Token, Query(status, search));
                    RequestApi.NumbersOf(page).ShouldNotContain(n => hidden.Contains(n), because);
                    RequestApi.NumbersOf(page).ShouldBe(expected, because);
                    page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(expected.Length, because);
                }
            }

            (await RawPageAsync(client, user.Token, Query(search: "Bora'ya")))
                .ShouldBe(await RawPageAsync(client, user.Token, Query(search: "Qwxyz bulunmaz")));
            (await RawPageAsync(client, user.Token, Query(status: "completed", search: hidden[5])))
                .ShouldBe(await RawPageAsync(client, user.Token, Query(status: "completed", search: "Qwxyz bulunmaz")));
        }
    }

    [Fact]
    public async Task WithoutViewOwn_AFilteredRequest_Is403()
    {
        // spec 0013, AC-8: the screen's permission is unchanged; a filter does not open it
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");

        foreach (var token in new[] { scene.Requester.Token, admin, departmentManager })
        {
            using var response = await RequestApi.GetAsync(
                client, token, RequestApi.AssignedPath + Query(status: "assigned", search: "Yazıcı"));
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Theory]
    [InlineData("status", "unknown", "Geçerli bir seçim yapın.")]
    [InlineData("status", "1", "Geçerli bir seçim yapın.")]
    [InlineData("status", "Assigned", "Geçerli bir seçim yapın.")]
    [InlineData("search", "101a", "En fazla 100 karakter olabilir.")]
    [InlineData("search", "101ş", "En fazla 100 karakter olabilir.")]
    [InlineData("search", "nul", "Bu alanda kullanılamayan bir karakter var.")]
    public async Task AnUnknownStatus_OrA101CharacterSearch_IsATurkishValidationError(string field, string value, string message)
    {
        // spec 0013, AC-9 (R-7)
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var query = field == "status" ? Query(status: value)
            : value == "nul" ? "?search=ab%00cd"
            : Query(search: new string(value[^1], 101));

        using var response = await RequestApi.GetAsync(client, scene.Ayse.Token, RequestApi.AssignedPath + query);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString())
            .ShouldBe([message]);
    }

    [Fact]
    public async Task A100CharacterSearch_AndUnreachableStatuses_AreAccepted()
    {
        // spec 0013, AC-9: 100 characters (Turkish letters counted as one) are accepted; the 4 statuses an assigned
        // request cannot be in are valid values with an empty result (R-7)
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var title = new string('ğ', 100);
        var number = await AssignedAsync(client, connectionString, scene, scene.Ayse.Id, title);

        using var turkish = await PageAsync(client, scene.Ayse.Token, Query(search: $" {title} "));
        RequestApi.NumbersOf(turkish).ShouldBe([number]);

        foreach (var status in new[] { "pendingApproval", "forwardedToUnit", "rejected", "cancelled" })
        {
            using var page = await PageAsync(client, scene.Ayse.Token, Query(status: status));
            RequestApi.NumbersOf(page).ShouldBeEmpty(status);
            page.RootElement.GetProperty("hasAnyAssigned").GetBoolean().ShouldBeTrue(status);
        }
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

    /// <summary>A BT Yazılım request by the scene's requester, assigned to <paramref name="assignee"/> in <paramref name="stored"/>.</summary>
    private static async Task<string> AssignedAsync(
        HttpClient client, string connectionString, UnitScene scene, Guid assignee, string title, string stored = "Assigned")
    {
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token, title);
        await RequestApi.SetAssigneeAsync(connectionString, number, assignee);
        await RequestApi.SetStatusAsync(connectionString, number, stored);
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
        using var response = await RequestApi.GetAsync(client, token, RequestApi.AssignedPath + query);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonDocument> PageAsync(HttpClient client, string token, string query)
    {
        using var response = await RequestApi.GetAsync(client, token, RequestApi.AssignedPath + query);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await RequestApi.JsonOf(response);
    }
}
