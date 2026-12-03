using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>HTTP and database helpers for the spec 0005 user-administration tests.</summary>
public static class UserAdminApi
{
    public const string UsersPath = "/api/admin/users";
    public const string DepartmentsPath = "/api/admin/departments";
    public const string RefreshPath = "/api/auth/refresh";

    public static readonly Guid HumanResources = Guid.Parse("019aa000-0000-7000-8000-000000000001");
    public static readonly Guid Accounting = Guid.Parse("019aa000-0000-7000-8000-000000000002");
    public static readonly Guid Finance = Guid.Parse("019aa000-0000-7000-8000-000000000003");
    public static readonly Guid Operations = Guid.Parse("019aa000-0000-7000-8000-000000000004");

    /// <summary>Sets a user's active flag straight in the database: a precondition, not the behavior under test.</summary>
    public static async Task SetActiveDirectlyAsync(AuthTestHost host, Guid userId, bool isActive)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        user.ShouldNotBeNull();
        user.IsActive = isActive;
        (await users.UpdateAsync(user)).Succeeded.ShouldBeTrue();
    }

    /// <summary>Creates a user with a chosen name and department (password <see cref="AuthTestHost.Password"/>).</summary>
    public static async Task<Guid> SeedNamedUserAsync(
        AuthTestHost host, string fullName, string email, Guid departmentId, params string[] roles)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            FullName = fullName,
            DepartmentId = departmentId,
        };
        (await users.CreateAsync(user, AuthTestHost.Password)).Succeeded.ShouldBeTrue();
        foreach (var role in roles)
        {
            (await users.AddToRoleAsync(user, role)).Succeeded.ShouldBeTrue();
        }

        return user.Id;
    }

    /// <summary>A signed-in system administrator (named "Zeynep Yönetici", in Operasyon): their id and access token.</summary>
    public static async Task<(Guid Id, string Token)> SignedInAdminAsync(AuthTestHost host, HttpClient client, string email = "yonetici@test.local")
    {
        var id = await SeedNamedUserAsync(host, "Zeynep Yönetici", email, Operations, "Admin");
        var (token, _) = await AuthClient.SignInAsync(client, email);
        return (id, token);
    }

    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>GETs <paramref name="path"/>, expects success and returns the JSON body.</summary>
    public static async Task<JsonDocument> GetJsonAsync(HttpClient client, string path, string token)
    {
        using var response = await SendAsync(client, HttpMethod.Get, path, token);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>The full names of a list page, in order.</summary>
    public static string[] NamesOf(JsonDocument page) =>
        page.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("fullName").GetString()!).ToArray();

    /// <summary>The user's current version, as the edit page would read it.</summary>
    public static async Task<string> VersionOfAsync(HttpClient client, string token, Guid userId)
    {
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{userId}", token);
        return detail.RootElement.GetProperty("version").GetString()!;
    }

    /// <summary>An edit body; extra fields (an e-mail) can be added by passing an anonymous object instead.</summary>
    public static object EditBody(string fullName, Guid departmentId, string[] roles, string version) =>
        new { fullName, departmentId = departmentId.ToString(), roles, version };

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, string token, Guid userId, object body) =>
        SendAsync(client, HttpMethod.Put, $"{UsersPath}/{userId}", token, body);

    /// <summary>Edits with the current version.</summary>
    public static async Task<HttpResponseMessage> UpdateFreshAsync(
        HttpClient client, string token, Guid userId, string fullName, Guid departmentId, params string[] roles) =>
        await UpdateAsync(client, token, userId, EditBody(fullName, departmentId, roles, await VersionOfAsync(client, token, userId)));

    public static Task<HttpResponseMessage> SetActiveAsync(HttpClient client, string token, Guid userId, bool activate, string version) =>
        SendAsync(client, HttpMethod.Post, $"{UsersPath}/{userId}/{(activate ? "activate" : "deactivate")}", token, new { version });

    /// <summary>Deactivates or reactivates with the current version.</summary>
    public static async Task<HttpResponseMessage> SetActiveFreshAsync(HttpClient client, string token, Guid userId, bool activate) =>
        await SetActiveAsync(client, token, userId, activate, await VersionOfAsync(client, token, userId));

    /// <summary>The audit entries about <paramref name="userId"/>: action, actor and details, oldest first.</summary>
    public static async Task<List<(string Action, Guid Actor, string Details)>> AuditOfAsync(string connectionString, Guid userId)
    {
        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new Npgsql.NpgsqlCommand(
            "SELECT action, actor_user_id, details FROM audit.audit_log WHERE subject_type = 'User' AND subject_id = @id ORDER BY occurred_at, id",
            connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var entries = new List<(string, Guid, string)>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            entries.Add((reader.GetString(0), reader.GetGuid(1), reader.GetString(2)));
        }

        return entries;
    }

    public static async Task<string?> DetailOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }

    public static async Task<string?> CodeOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
