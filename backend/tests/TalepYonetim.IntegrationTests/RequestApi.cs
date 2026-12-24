using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>HTTP and database helpers for the spec 0004 request tests.</summary>
public static class RequestApi
{
    public const string CategoriesPath = "/api/catalog/categories";
    public const string RequestsPath = "/api/requests";
    public const string MinePath = "/api/requests/mine";
    public const string UnitPath = "/api/requests/unit";
    public const string AssignedPath = "/api/requests/assigned-to-me";

    /// <summary>The seeded "BT Yazılım" and "BT Sistem" departments (spec 0010, R-1).</summary>
    public static readonly Guid ItSoftware = Guid.Parse("019aa000-0000-7000-8000-000000000005");
    public static readonly Guid ItSystem = Guid.Parse("019aa000-0000-7000-8000-000000000006");

    /// <summary>Seed ids (Catalog SeedCategories): a BT Yazılım and a BT Sistem category.</summary>
    public const string HataBildirimi = "019ad000-0000-7000-8000-000000000101";
    public const string Sunucu = "019ad000-0000-7000-8000-000000000203";

    /// <summary>A valid new-request body; <paramref name="title"/> varies it.</summary>
    public static object ValidBody(string title = "Yazıcı çalışmıyor") => new
    {
        itUnit = "software",
        categoryId = HataBildirimi,
        priority = "high",
        title,
        description = "Üçüncü kattaki yazıcı kağıt sıkıştırıyor.",
    };

    /// <summary>A seeded user with <paramref name="roles"/>, signed in: their id and access token.</summary>
    public static async Task<(Guid UserId, string Token)> SignedInUserAsync(AuthTestHost host, HttpClient client, string email, params string[] roles)
    {
        var id = await host.SeedUserAsync(email, roles.Length == 0 ? ["Requester"] : roles);
        var (token, _) = await AuthClient.SignInAsync(client, email);
        return (id, token);
    }

    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string? token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, RequestsPath) { Content = JsonContent.Create(body) };
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a valid request and returns its number.</summary>
    public static async Task<string> CreateAsync(HttpClient client, string token, string title = "Yazıcı çalışmıyor")
    {
        using var response = await PostAsync(client, token, ValidBody(title));
        response.EnsureSuccessStatusCode();
        return (await JsonOf(response)).RootElement.GetProperty("number").GetString()!;
    }

    public static async Task<JsonDocument> JsonOf(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>
    /// Puts a request in <paramref name="status"/> (the stored enum name, e.g. <c>PendingApproval</c>)
    /// straight in the database: today a new request can only reach "Birime İletildi", so the other
    /// statuses are test data (spec 0009, Constraints; plan 0009, Risk 12).
    /// </summary>
    public static async Task SetStatusAsync(string connectionString, string number, string status)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("UPDATE requests.request SET status = @status WHERE number = @number", connection);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("number", number);
        (await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    /// <summary>The single scalar result of <paramref name="sql"/>.</summary>
    public static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    /// <summary>A valid new-request body in BT Sistem.</summary>
    public static object SystemBody(string title = "Sunucu yanıt vermiyor") => new
    {
        itUnit = "system",
        categoryId = Sunucu,
        priority = "medium",
        title,
        description = "Uygulama sunucusu sabahtan beri kapalı.",
    };

    /// <summary>Creates a valid BT Sistem request and returns its number.</summary>
    public static async Task<string> CreateSystemAsync(HttpClient client, string token, string title = "Sunucu yanıt vermiyor")
    {
        using var response = await PostAsync(client, token, SystemBody(title));
        response.EnsureSuccessStatusCode();
        return (await JsonOf(response)).RootElement.GetProperty("number").GetString()!;
    }

    /// <summary>A named user in <paramref name="departmentId"/> with <paramref name="roles"/>, signed in.</summary>
    public static async Task<(Guid UserId, string Token)> SignedInNamedAsync(
        AuthTestHost host, HttpClient client, string fullName, string email, Guid departmentId, params string[] roles)
    {
        var id = await UserAdminApi.SeedNamedUserAsync(host, fullName, email, departmentId, roles);
        var (token, _) = await AuthClient.SignInAsync(client, email);
        return (id, token);
    }

    /// <summary>Takes <paramref name="role"/> away from a user straight in the database: a precondition, not the behavior under test.</summary>
    public static async Task RemoveRoleAsync(AuthTestHost host, Guid userId, string role)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        user.ShouldNotBeNull();
        (await users.RemoveFromRoleAsync(user, role)).Succeeded.ShouldBeTrue();
    }

    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string token, string path) =>
        UserAdminApi.SendAsync(client, HttpMethod.Get, path, token);

    /// <summary>The request detail as <paramref name="token"/>'s user sees it; expects success.</summary>
    public static Task<JsonDocument> DetailAsync(HttpClient client, string token, string number) =>
        UserAdminApi.GetJsonAsync(client, $"{RequestsPath}/{number}", token);

    /// <summary>The request's version as the detail screen reads it.</summary>
    public static async Task<uint> VersionOfAsync(HttpClient client, string token, string number)
    {
        using var detail = await DetailAsync(client, token, number);
        return detail.RootElement.GetProperty("version").GetUInt32();
    }

    /// <summary>POSTs an assignment with an explicit version.</summary>
    public static Task<HttpResponseMessage> AssignAsync(HttpClient client, string token, string number, Guid? assigneeId, uint? version) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, $"{RequestsPath}/{number}/assignment", token, new { assigneeId, version });

    /// <summary>Reads the current version as <paramref name="token"/>'s user, then assigns with it.</summary>
    public static async Task<HttpResponseMessage> AssignFreshAsync(HttpClient client, string token, string number, Guid assigneeId) =>
        await AssignAsync(client, token, number, assigneeId, await VersionOfAsync(client, token, number));

    /// <summary>POSTs a claim (spec 0020) with an explicit version.</summary>
    public static Task<HttpResponseMessage> ClaimAsync(HttpClient client, string token, string number, uint? version) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, $"{RequestsPath}/{number}/claim", token, new { version });

    /// <summary>Reads the current version as <paramref name="token"/>'s user, then claims with it.</summary>
    public static async Task<HttpResponseMessage> ClaimFreshAsync(HttpClient client, string token, string number) =>
        await ClaimAsync(client, token, number, await VersionOfAsync(client, token, number));

    /// <summary>POSTs a release (spec 0023) with an explicit version.</summary>
    public static Task<HttpResponseMessage> ReleaseAsync(HttpClient client, string token, string number, uint? version) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, $"{RequestsPath}/{number}/release", token, new { version });

    /// <summary>Reads the current version as <paramref name="token"/>'s user, then releases with it.</summary>
    public static async Task<HttpResponseMessage> ReleaseFreshAsync(HttpClient client, string token, string number) =>
        await ReleaseAsync(client, token, number, await VersionOfAsync(client, token, number));

    /// <summary>Sets a request's assignee straight in the database (test data for statuses the app cannot reach yet).</summary>
    public static async Task SetAssigneeAsync(string connectionString, string number, Guid? assigneeId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("UPDATE requests.request SET assignee_id = @assignee WHERE number = @number", connection);
        command.Parameters.AddWithValue("assignee", (object?)assigneeId ?? DBNull.Value);
        command.Parameters.AddWithValue("number", number);
        (await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    /// <summary>POSTs a status change (spec 0011) with an explicit version.</summary>
    public static Task<HttpResponseMessage> ChangeStatusAsync(HttpClient client, string token, string number, string? status, uint? version) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, $"{RequestsPath}/{number}/status", token, new { status, version });

    /// <summary>Reads the current version as <paramref name="token"/>'s user, then changes the status with it.</summary>
    public static async Task<HttpResponseMessage> ChangeStatusFreshAsync(HttpClient client, string token, string number, string status) =>
        await ChangeStatusAsync(client, token, number, status, await VersionOfAsync(client, token, number));

    /// <summary>POSTs a status change with a resolution note (spec 0012, R-7), reading the current version first.</summary>
    public static async Task<HttpResponseMessage> ChangeStatusFreshAsync(HttpClient client, string token, string number, string status, string? resolutionNote) =>
        await UserAdminApi.SendAsync(
            client, HttpMethod.Post, $"{RequestsPath}/{number}/status", token, new { status, version = await VersionOfAsync(client, token, number), resolutionNote });

    /// <summary>POSTs a comment, or an internal note (spec 0012).</summary>
    public static Task<HttpResponseMessage> CommentAsync(HttpClient client, string token, string number, string? body, bool? isInternal = null) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, $"{RequestsPath}/{number}/comments", token, new { body, @internal = isInternal });

    /// <summary>POSTs a comment and expects it written.</summary>
    public static async Task CommentOkAsync(HttpClient client, string token, string number, string body, bool isInternal = false)
    {
        using var response = await CommentAsync(client, token, number, body, isInternal);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Waits until <paramref name="count"/> sessions of this database wait on a lock.</summary>
    public static async Task WaitForLockWaitersAsync(string connectionString, int count, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (true)
        {
            var waiting = await RequestApi.ScalarAsync<long>(
                connectionString,
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            if (waiting >= count)
            {
                return;
            }

            DateTimeOffset.UtcNow.ShouldBeLessThan(deadline, $"timed out waiting for {count} lock waiters");
            await Task.Delay(50, ct);
        }
    }

    /// <summary>The numbers of a list page, in order.</summary>
    public static string[] NumbersOf(JsonDocument page) =>
        page.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("number").GetString()!).ToArray();

    /// <summary>Everything that an assignment, a status change or a comment writes, to show a refused one wrote nothing.</summary>
    public static async Task<string> FootprintAsync(string connectionString, string number) =>
        await ScalarAsync<string>(
            connectionString,
            $"SELECT r.status || '/' || coalesce(r.assignee_id::text, '-') || '/' || r.xmin::text "
            + $"|| '/' || (SELECT count(*) FROM requests.request_history h WHERE h.request_id = r.id) "
            + $"|| '/' || (SELECT count(*) FROM audit.audit_log a WHERE a.subject_id = r.id) "
            + $"|| '/' || (SELECT count(*) FROM requests.request_comment c WHERE c.request_id = r.id) "
            + $"FROM requests.request r WHERE r.number = '{number}'");
}

/// <summary>
/// The people of the spec 0010 tests, signed in (5 logins: the login rate limit allows 10 a minute per host):
/// the BT Yazılım manager, two BT Yazılım staff, a requester in Muhasebe and the BT Sistem manager.
/// </summary>
public sealed record UnitScene(
    (Guid Id, string Token) Manager,
    (Guid Id, string Token) Ayse,
    (Guid Id, string Token) Bora,
    (Guid Id, string Token) Requester,
    (Guid Id, string Token) SystemManager)
{
    public const string ManagerName = "Mert Yönetici";
    public const string AyseName = "Ayşe Yılmaz";
    public const string BoraName = "Bora Kaya";
    public const string RequesterName = "Rana Talep";

    public static async Task<UnitScene> CreateAsync(AuthTestHost host, HttpClient client) => new(
        await RequestApi.SignedInNamedAsync(host, client, ManagerName, "mert@test.local", RequestApi.ItSoftware, "ItUnitManager"),
        await RequestApi.SignedInNamedAsync(host, client, AyseName, "ayse@test.local", UserAdminApi.Accounting, "SoftwareStaff"),
        await RequestApi.SignedInNamedAsync(host, client, BoraName, "bora@test.local", RequestApi.ItSoftware, "SoftwareStaff"),
        await RequestApi.SignedInNamedAsync(host, client, RequesterName, "rana@test.local", UserAdminApi.Accounting, "Requester"),
        await RequestApi.SignedInNamedAsync(host, client, "Selin Sistem", "selin@test.local", RequestApi.ItSystem, "ItUnitManager"));
}
