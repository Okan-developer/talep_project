using System.Text.Json;
using Npgsql;

namespace TalepYonetim.IntegrationTests;

/// <summary>HTTP and database helpers for the spec 0015 notification tests.</summary>
public static class NotificationApi
{
    public const string ListPath = "/api/notifications";
    public const string UnreadCountPath = "/api/notifications/unread-count";
    public const string ReadAllPath = "/api/notifications/read-all";

    public static string ReadPath(Guid id) => $"/api/notifications/{id}/read";

    /// <summary>A notification as stored: whom it is for, its kind and the rest of its content.</summary>
    public sealed record Stored(Guid RecipientId, string Kind, string RequestNumber, string RequestTitle, string ActorName, bool IsRead);

    /// <summary>Every stored notification of the request <paramref name="number"/>, in the order they were written.</summary>
    public static async Task<List<Stored>> OfRequestAsync(string connectionString, string number)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT recipient_id, kind, request_number, request_title, actor_name, read_at IS NOT NULL "
            + "FROM notifications.notifications WHERE request_number = @number ORDER BY occurred_at, id",
            connection);
        command.Parameters.AddWithValue("number", number);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<Stored>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new Stored(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetBoolean(5)));
        }

        return rows;
    }

    /// <summary>The (recipient, kind) pairs of the request's notifications, ordered for comparison.</summary>
    public static async Task<(Guid RecipientId, string Kind)[]> RecipientsOfAsync(string connectionString, string number) =>
        (await OfRequestAsync(connectionString, number))
            .Select(n => (n.RecipientId, n.Kind))
            .OrderBy(n => n.Kind, StringComparer.Ordinal)
            .ThenBy(n => n.RecipientId)
            .ToArray();

    /// <summary>All stored notifications, to show that something wrote none.</summary>
    public static Task<long> CountAllAsync(string connectionString) =>
        RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM notifications.notifications");

    /// <summary>
    /// Stores <paramref name="count"/> unread notifications for <paramref name="recipientId"/> straight in the database,
    /// one minute apart, the last one newest; their titles are <c>Bildirim 1</c>…<c>Bildirim n</c>. Test data for paging.
    /// </summary>
    public static async Task SeedAsync(string connectionString, Guid recipientId, int count)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var start = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        for (var i = 1; i <= count; i++)
        {
            await using var command = new NpgsqlCommand(
                "INSERT INTO notifications.notifications (id, recipient_id, kind, request_id, request_number, request_title, actor_name, occurred_at) "
                + "VALUES (@id, @recipient, 'AssignedToYou', @request, @number, @title, 'Mert Yönetici', @at)",
                connection);
            var at = start.AddMinutes(i);
            command.Parameters.AddWithValue("id", Guid.CreateVersion7(at));
            command.Parameters.AddWithValue("recipient", recipientId);
            command.Parameters.AddWithValue("request", Guid.CreateVersion7(at));
            command.Parameters.AddWithValue("number", $"TLP-2026-{i:D6}");
            command.Parameters.AddWithValue("title", $"Bildirim {i}");
            command.Parameters.AddWithValue("at", at);
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    public static Task<JsonDocument> ListAsync(HttpClient client, string token, string query = "") =>
        UserAdminApi.GetJsonAsync(client, ListPath + query, token);

    public static async Task<int> UnreadCountAsync(HttpClient client, string token)
    {
        using var body = await UserAdminApi.GetJsonAsync(client, UnreadCountPath, token);
        return body.RootElement.GetProperty("count").GetInt32();
    }

    public static Task<HttpResponseMessage> MarkReadAsync(HttpClient client, string? token, Guid id) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, ReadPath(id), token);

    public static Task<HttpResponseMessage> ReadAllAsync(HttpClient client, string? token) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, ReadAllPath, token);

    /// <summary>The titles of a list page, in order.</summary>
    public static string[] TitlesOf(JsonDocument page) =>
        page.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("requestTitle").GetString()!).ToArray();
}
