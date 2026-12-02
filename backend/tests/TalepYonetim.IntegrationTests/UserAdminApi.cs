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

    public static async Task<string?> DetailOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }
}
