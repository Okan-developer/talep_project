using System.Net;
using System.Text.Json;
using Shouldly;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0005, AC-2 / AC-3 / AC-10 (R-2, R-3): the user list, its Turkish order, search, filters and the detail.</summary>
[Trait("Category", "Integration")]
public sealed class UserListTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheList_IsInTurkishAlphabeticalOrder_WithTheColumnsOfR2()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "Derya Su", "derya@test.local", Finance, "Requester");
        var cagla = await SeedNamedUserAsync(host, "Çağla Er", "cagla@test.local", Accounting, "Requester", "ItUnitManager");
        await SeedNamedUserAsync(host, "Cem Ak", "cem@test.local", Accounting, "Requester");
        await SetActiveDirectlyAsync(host, cagla, false);

        using var page = await GetJsonAsync(client, UsersPath, token);

        // Ordinal order would put Ç after D; a non-Turkish collation would put Çağla before Cem.
        NamesOf(page).ShouldBe(["Cem Ak", "Çağla Er", "Derya Su", "Zeynep Yönetici"]);
        var row = page.RootElement.GetProperty("items")[1];
        row.GetProperty("email").GetString().ShouldBe("cagla@test.local");
        row.GetProperty("departmentName").GetString().ShouldBe("Muhasebe");
        row.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester", "ItUnitManager"]);
        row.GetProperty("isActive").GetBoolean().ShouldBeFalse();
    }

    [Theory]
    [InlineData(21, 2, 1)]
    [InlineData(20, 1, 20)]
    public async Task Pages_HoldTwentyUsers(int users, int lastPage, int onLastPage)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        for (var i = 1; i < users; i++)
        {
            await SeedNamedUserAsync(host, $"Kullanıcı {i:D2}", $"k{i}@test.local", Accounting, "Requester");
        }

        using var last = await GetJsonAsync(client, $"{UsersPath}?page={lastPage}", token);
        using var after = await GetJsonAsync(client, $"{UsersPath}?page={lastPage + 1}", token);

        last.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(users);
        last.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);
        NamesOf(last).Length.ShouldBe(onLastPage);
        NamesOf(after).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("İSMAİL")]
    [InlineData("ismail")]
    [InlineData("  ismail  ")]
    [InlineData("SMA")]
    [InlineData("kaya@te")]
    [InlineData("KAYA@TE")]
    public async Task Search_FindsAnyPartOfNameOrEmail_TurkishCaseInsensitively(string term)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "İsmail Kaya", "ikaya@test.local", Accounting, "Requester");
        await SeedNamedUserAsync(host, "Irmak Işık", "irmak@test.local", Accounting, "Requester");

        using var page = await GetJsonAsync(client, $"{UsersPath}?search={Uri.EscapeDataString(term)}", token);

        NamesOf(page).ShouldBe(["İsmail Kaya"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ABlankSearch_FiltersNothing(string term)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "İsmail Kaya", "ikaya@test.local", Accounting, "Requester");

        using var page = await GetJsonAsync(client, $"{UsersPath}?search={Uri.EscapeDataString(term)}", token);

        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
    }

    [Theory]
    [InlineData("%00")]
    [InlineData("ab%00cd")]
    public async Task ANulInTheSearch_IsATurkishValidationError_NotA500(string encoded)
    {
        // spec 0028, CB-1 (B-25): PostgreSQL text refuses NUL, so the search says so as a field error
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var response = await AuthClient.GetWithTokenAsync(client, $"{UsersPath}?search={encoded}", token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        problem.RootElement.GetProperty("errors").GetProperty("search").EnumerateArray().Select(m => m.GetString())
            .ShouldBe(["Bu alanda kullanılamayan bir karakter var."]);
    }

    [Fact]
    public async Task ANulAndAnUnknownRole_AreReportedTogether()
    {
        // spec 0028, PB-3 / G2: the NUL error comes with the other filters' errors, in one answer
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var response = await AuthClient.GetWithTokenAsync(client, $"{UsersPath}?search=a%00&role=Nobody", token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var errors = problem.RootElement.GetProperty("errors");
        errors.GetProperty("search").EnumerateArray().Select(m => m.GetString()).ShouldBe(["Bu alanda kullanılamayan bir karakter var."]);
        errors.GetProperty("role").EnumerateArray().Select(m => m.GetString()).ShouldBe(["Geçerli bir seçim yapın."]);
    }

    [Fact]
    public async Task OtherControlCharacters_AreSearchedAsTyped()
    {
        // spec 0028, PB-1 / S1: only NUL is refused; a tab or another control character matches as typed
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "Ali\tVeli", "aliveli@test.local", Accounting, "Requester");
        await SeedNamedUserAsync(host, "Ali Veli", "ali.veli@test.local", Accounting, "Requester");

        using var tab = await GetJsonAsync(client, $"{UsersPath}?search={Uri.EscapeDataString("i\tV")}", token);
        using var bell = await GetJsonAsync(client, $"{UsersPath}?search=%07", token);

        NamesOf(tab).ShouldBe(["Ali\tVeli"]);
        bell.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    public async Task WildcardCharacters_AreSearchedLiterally(string term)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "İsmail Kaya", "ikaya@test.local", Accounting, "Requester");

        using var page = await GetJsonAsync(client, $"{UsersPath}?search={Uri.EscapeDataString(term)}", token);

        NamesOf(page).ShouldBeEmpty();
    }

    [Fact]
    public async Task DepartmentRoleAndStatus_TogetherShowOnlyUsersMatchingAll()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "Ahmet Uyar", "ahmet@test.local", Accounting, "DepartmentManager");
        await SeedNamedUserAsync(host, "Burak Tan", "burak@test.local", Finance, "DepartmentManager");
        await SeedNamedUserAsync(host, "Can Ay", "can@test.local", Accounting, "Requester");
        var deniz = await SeedNamedUserAsync(host, "Deniz Ok", "deniz@test.local", Accounting, "DepartmentManager");
        await SetActiveDirectlyAsync(host, deniz, false);

        using var active = await GetJsonAsync(
            client, $"{UsersPath}?departmentId={Accounting}&role=DepartmentManager&status=active", token);
        using var inactive = await GetJsonAsync(
            client, $"{UsersPath}?departmentId={Accounting}&role=DepartmentManager&status=inactive", token);
        using var none = await GetJsonAsync(client, $"{UsersPath}?search=ahmet&departmentId={Finance}", token);

        NamesOf(active).ShouldBe(["Ahmet Uyar"]);
        NamesOf(inactive).ShouldBe(["Deniz Ok"]);
        NamesOf(none).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("role=Owner")]
    [InlineData("role=admin")]
    [InlineData("status=pasif")]
    [InlineData("departmentId=muhasebe")]
    [InlineData("page=0")]
    public async Task AnUnknownFilterValue_IsAFieldError(string query)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var response = await SendAsync(client, HttpMethod.Get, $"{UsersPath}?{query}", token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TheDetail_ShowsTheUserWithAVersion_AndAnUnknownOrMalformedIdIsNotFound()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");

        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        using var unknown = await SendAsync(client, HttpMethod.Get, $"{UsersPath}/{Guid.CreateVersion7()}", token);
        using var malformed = await SendAsync(client, HttpMethod.Get, $"{UsersPath}/abc", token);

        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Ayşe Yılmaz");
        detail.RootElement.GetProperty("email").GetString().ShouldBe("ayse@test.local");
        detail.RootElement.GetProperty("departmentId").GetGuid().ShouldBe(Accounting);
        detail.RootElement.GetProperty("isActive").GetBoolean().ShouldBeTrue();
        detail.RootElement.GetProperty("version").GetString().ShouldNotBeNullOrEmpty();
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DetailOf(unknown)).ShouldBe("Kullanıcı bulunamadı.");
        malformed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TheDepartments_AreTheSixInTurkishOrder()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var departments = await GetJsonAsync(client, DepartmentsPath, token);

        departments.RootElement.EnumerateArray().Select(d => d.GetProperty("name").GetString())
            .ShouldBe(["BT Sistem", "BT Yazılım", "Finans", "İnsan Kaynakları", "Muhasebe", "Operasyon"]);
    }
}
