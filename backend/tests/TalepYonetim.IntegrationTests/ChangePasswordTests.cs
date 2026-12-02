using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0007, AC-4 / AC-5 (R-4, R-6): changing one's own password and the rules a new one obeys.</summary>
[Trait("Category", "Integration")]
public sealed class ChangePasswordTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Email = "parola@test.local";
    private const string NewPassword = "yeni parola çşğ";

    [Fact]
    public async Task Success_TheOldPasswordStopsWorking_AndTheNewOneSignsIn()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var changed = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword);

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var old = await AuthClient.LoginAsync(client, Email, AuthTestHost.Password);
        old.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PasswordApi.CodeOf(old)).ShouldBe("invalid_credentials");
        using var fresh = await AuthClient.LoginAsync(client, Email, NewPassword);
        fresh.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Success_KeepsLeadingAndTrailingSpaces_AsTyped()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var changed = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, "  boşluklu parola  ");

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var trimmed = await AuthClient.LoginAsync(client, Email, "boşluklu parola");
        trimmed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var exact = await AuthClient.LoginAsync(client, Email, "  boşluklu parola  ");
        exact.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("", "yeni-parola-1", "yeni-parola-1", "currentPassword", "Bu alan zorunludur.")]
    [InlineData(AuthTestHost.Password, "kisa-paro", "kisa-paro", "newPassword", "En az 10 karakter olmalıdır.")]
    [InlineData(AuthTestHost.Password, "          ", "          ", "newPassword", "Parola yalnızca boşluktan oluşamaz.")]
    [InlineData(AuthTestHost.Password, "yeni-parola-1", "yeni-parola-2", "newPasswordConfirmation", "Yeni parola ile tekrarı aynı değil.")]
    [InlineData(AuthTestHost.Password, AuthTestHost.Password, AuthTestHost.Password, "newPassword", "Yeni parola mevcut paroladan farklı olmalıdır.")]
    public async Task Invalid_IsRefusedWithATurkishFieldError_AndThePasswordStays(
        string current, string next, string confirmation, string field, string message)
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var refused = await PasswordApi.ChangeAsync(client, access, refresh, current, next, confirmation);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PasswordApi.FieldErrorOf(refused, field)).ShouldBe(message);
        using var stillOld = await AuthClient.LoginAsync(client, Email, AuthTestHost.Password);
        stillOld.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Invalid_A129CharacterPassword_IsRefused_And128IsAccepted()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var tooLong = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, new string('ş', 129));
        using var longest = await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, new string('ş', 128));

        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PasswordApi.FieldErrorOf(tooLong, "newPassword")).ShouldBe("En fazla 128 karakter olabilir.");
        longest.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Invalid_ARequestWithoutBodyFields_ChangesNothing()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var request = PasswordApi.Request(access, refresh, new { });
        using var refused = await client.SendAsync(request, TestContext.Current.CancellationToken);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var stillOld = await AuthClient.LoginAsync(client, Email, AuthTestHost.Password);
        stillOld.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task NoResponse_HoldsAPassword_AHash_OrAToken()
    {
        // VERIFY round 1, V-2 (AC-8): every answer of the password and profile endpoints — success,
        // wrong current password, a rule refusal, a format refusal — headers and body alike.
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        var userId = await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);
        var hashBefore = await PasswordHashAsync(connectionString, userId);
        const string Wrong = "yanlis-mevcut-parola";

        var answers = new List<HttpResponseMessage>
        {
            await PasswordApi.ChangeAsync(client, access, refresh, Wrong, NewPassword),
            await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, AuthTestHost.Password),
            await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, "kisa-paro"),
            await PasswordApi.ChangeAsync(client, access, refresh, AuthTestHost.Password, NewPassword),
            await AuthClient.GetWithTokenAsync(client, "/api/auth/profile", access),
        };
        var hashAfter = await PasswordHashAsync(connectionString, userId);

        answers.Select(a => a.StatusCode).ShouldBe(
        [
            HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest,
            HttpStatusCode.NoContent, HttpStatusCode.OK,
        ]);
        foreach (var answer in answers)
        {
            var body = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            // Review round 4, M-1: System.Text.Json escapes non-ASCII and '+' (\uXXXX), so the body is
            // also searched decoded, and the raw text for the escaped form too.
            var text = answer.Headers + "\n" + answer.Content.Headers + "\n" + body + "\n" + DecodedStrings(body);
            foreach (var secret in new[] { AuthTestHost.Password, NewPassword, Wrong, refresh, access, hashBefore, hashAfter })
            {
                text.ShouldNotContain(secret);
                text.ShouldNotContain(JsonEncodedText.Encode(secret).ToString());
            }

            answer.Dispose();
        }
    }

    /// <summary>Every property name and string value of a JSON body, unescaped; empty for a non-JSON body.</summary>
    private static string DecodedStrings(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        var found = new List<string>();
        using var document = JsonDocument.Parse(body);
        Collect(document.RootElement);
        return string.Join('\n', found);

        void Collect(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        found.Add(property.Name);
                        Collect(property.Value);
                    }

                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                    {
                        Collect(item);
                    }

                    break;
                case JsonValueKind.String:
                    found.Add(element.GetString()!);
                    break;
            }
        }
    }

    private static Task<string> PasswordHashAsync(string connectionString, Guid userId) =>
        RequestApi.ScalarAsync<string>(connectionString, $"SELECT password_hash FROM identity.\"user\" WHERE id = '{userId}'");

    private async Task<AuthTestHost> StartAsync()
    {
        var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        await host.SeedUserAsync(Email, "Requester");
        return host;
    }
}

/// <summary>Password-change calls over raw HTTP; the refresh cookie is sent explicitly.</summary>
public static class PasswordApi
{
    public const string Path = "/api/auth/password";

    public static HttpRequestMessage Request(string accessToken, string? refresh, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (refresh is not null)
        {
            request.Headers.Add("Cookie", $"{AuthClient.CookieName}={refresh}");
        }

        return request;
    }

    public static async Task<HttpResponseMessage> ChangeAsync(
        HttpClient client, string accessToken, string? refresh, string current, string next, string? confirmation = null)
    {
        using var request = Request(accessToken, refresh, new
        {
            currentPassword = current,
            newPassword = next,
            newPasswordConfirmation = confirmation ?? next,
        });
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static async Task<string?> CodeOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public static async Task<string> FieldErrorOf(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("errors").GetProperty(field)[0].GetString()!;
    }
}
