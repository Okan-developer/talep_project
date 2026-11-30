using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace TalepYonetim.IntegrationTests;

/// <summary>HTTP and database helpers for the spec 0004 request tests.</summary>
public static class RequestApi
{
    public const string CategoriesPath = "/api/catalog/categories";
    public const string RequestsPath = "/api/requests";
    public const string MinePath = "/api/requests/mine";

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

    /// <summary>The single scalar result of <paramref name="sql"/>.</summary>
    public static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
