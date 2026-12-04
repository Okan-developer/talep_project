using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0006, AC-1…AC-5 / AC-12 (R-1…R-5, R-9): creating a user over the API.</summary>
[Trait("Category", "Integration")]
public sealed class CreateUserTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("Requester")]
    [InlineData("DepartmentManager")]
    [InlineData("SoftwareStaff")]
    [InlineData("SystemStaff")]
    [InlineData("ItUnitManager")]
    public async Task NonAdmin_IsForbidden_AndNothingIsCreated(string role)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        await host.SeedUserAsync("kullanici@test.local", role);
        var (token, _) = await AuthClient.SignInAsync(client, "kullanici@test.local");
        var before = await UserCountAsync(connectionString);

        using var anonymous = await CreateUserApi.CreateAsync(client, null, CreateUserApi.Body());
        using var forbidden = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body());

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DetailOf(anonymous)).ShouldBe("Bu işlem için giriş yapmanız gerekiyor.");
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DetailOf(forbidden)).ShouldBe("Bu işlem için yetkiniz yok.");
        (await UserCountAsync(connectionString)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
    }

    [Fact]
    public async Task ADeactivatedAdmin_WithAStillValidToken_CannotCreate()
    {
        // plan 0006, Risk 7: the token still carries the permission for up to 15 minutes
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (admin, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "İkinci Yönetici", "ikinci@test.local", Operations, "Admin");
        await SetActiveDirectlyAsync(host, admin, isActive: false);
        var before = await UserCountAsync(connectionString);

        using var refused = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body());

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CodeOf(refused)).ShouldBe("not_active_admin");
        (await UserCountAsync(connectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task Valid_CreatesAnActiveUser_WithTheGivenFields()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var created = await CreateUserApi.CreateAsync(
            client, token, CreateUserApi.Body("  Çağla Öztürk  ", "  Cagla.Ozturk@Test.Local ", Finance, ["ItUnitManager", "Requester"]));

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var body = await CreateUserApi.JsonOf(created);
        var id = body.RootElement.GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldBe($"/api/admin/users/{id}");
        body.RootElement.GetProperty("fullName").GetString().ShouldBe("Çağla Öztürk");
        body.RootElement.GetProperty("email").GetString().ShouldBe("Cagla.Ozturk@Test.Local");
        body.RootElement.GetProperty("initialPassword").GetString().ShouldNotBeNullOrEmpty();

        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token); // the spec 0005 edit page opens it
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Çağla Öztürk");
        detail.RootElement.GetProperty("email").GetString().ShouldBe("Cagla.Ozturk@Test.Local");
        detail.RootElement.GetProperty("departmentName").GetString().ShouldBe("Finans");
        detail.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester", "ItUnitManager"]);
        detail.RootElement.GetProperty("isActive").GetBoolean().ShouldBeTrue();

        using var list = await GetJsonAsync(client, $"{UsersPath}?search=çağla", token);
        var row = list.RootElement.GetProperty("items").EnumerateArray().Single();
        row.GetProperty("id").GetGuid().ShouldBe(id);
        row.GetProperty("isActive").GetBoolean().ShouldBeTrue();

        // spec 0005 applies to the new user: an edit and a deactivation work
        (await UpdateFreshAsync(client, token, id, "Çağla Demir", Finance, "Requester")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SetActiveFreshAsync(client, token, id, activate: false)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AnAdminRole_CanBeGiven()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        var (id, _) = await CreateUserApi.CreateUserAsync(client, token, "yeni.yonetici@test.local", "Admin");

        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Admin"]);
    }

    [Fact]
    public async Task TheInitialPassword_SignsIn_AndAppearsNowhereElse()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);

        using var first = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "bir@test.local"));
        var (id, password) = await CreateUserApi.CreatedOf(first);
        var (_, otherPassword) = await CreateUserApi.CreateUserAsync(client, token, "iki@test.local");

        password.Length.ShouldBe(16);
        password.ShouldNotBe(otherPassword);
        first.Headers.CacheControl!.NoStore.ShouldBeTrue();

        using var login = await AuthClient.LoginAsync(client, "bir@test.local", password);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var userToken = await AuthClient.AccessTokenOf(login);

        // Every other response the admin or the user can get now: none holds the password.
        var responses = new List<string>();
        foreach (var path in new[] { $"{UsersPath}/{id}", UsersPath, $"{UsersPath}?search=bir" })
        {
            using var response = await SendAsync(client, HttpMethod.Get, path, token);
            responses.Add(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        responses.Add(await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using (var me = await AuthClient.GetWithTokenAsync(client, "/api/auth/me", userToken))
        {
            responses.Add(await me.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        foreach (var text in responses)
        {
            CreateUserApi.ShouldNotHold(text, password);
        }

        // Only the hash is stored, never the password itself.
        var row = await RequestApi.ScalarAsync<string>(connectionString, $"SELECT u::text FROM identity.\"user\" u WHERE id = '{id}'");
        row.ShouldNotContain(password);
    }

    public static TheoryData<string, object, string> InvalidBodies => new()
    {
        { "fullName", CreateUserApi.Body(fullName: " "), "Bu alan zorunludur." },
        { "fullName", CreateUserApi.Body(fullName: "A"), "En az 2 karakter olmalıdır." },
        { "fullName", CreateUserApi.Body(fullName: new string('a', 101)), "En fazla 100 karakter olabilir." },
        { "email", CreateUserApi.Body(email: ""), "Bu alan zorunludur." },
        { "email", CreateUserApi.Body(email: "yeni.kisi.test.local"), "Geçerli bir e-posta adresi girin." },
        { "email", CreateUserApi.Body(email: "yeni@local"), "Geçerli bir e-posta adresi girin." },
        { "email", CreateUserApi.Body(email: "yeni kisi@test.local"), "Geçerli bir e-posta adresi girin." },
        { "email", CreateUserApi.Body(email: new string('a', 244) + "@test.local"), "En fazla 254 karakter olabilir." },
        { "roles", CreateUserApi.Body(roles: []), "En az bir rol seçin." },
        { "roles", CreateUserApi.Body(roles: ["Owner"]), "Geçerli bir seçim yapın." },
        { "departmentId", new { fullName = "Yeni Kişi", email = "yeni@test.local", departmentId = "muhasebe", roles = CreateUserApi.RequesterOnly }, "Geçerli bir seçim yapın." },
        { "departmentId", CreateUserApi.Body(department: Guid.Parse("019aa000-0000-7000-8000-000000000099")), "Geçerli bir seçim yapın." },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Invalid_IsRefusedPerField_AndNothingIsCreated(string field, object body, string message)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var before = await UserCountAsync(connectionString);

        using var refused = await CreateUserApi.CreateAsync(client, token, body);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CreateUserApi.ErrorsOf(refused))[field].ShouldBe([message]);
        (await UserCountAsync(connectionString)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(0);
    }

    [Fact]
    public async Task TheBoundaries_OfNameAndEmail_AreAccepted()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var email254 = new string('a', 243) + "@test.local";
        email254.Length.ShouldBe(254);

        using var shortest = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(fullName: "Çi", email: "ci@test.local"));
        using var longest = await CreateUserApi.CreateAsync(
            client, token, CreateUserApi.Body(fullName: string.Concat(Enumerable.Repeat("çşğİı", 20)), email: email254));
        using var turkishEmail = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "çağla.öz@şirket.com.tr"));

        shortest.StatusCode.ShouldBe(HttpStatusCode.Created);
        longest.StatusCode.ShouldBe(HttpStatusCode.Created);
        turkishEmail.StatusCode.ShouldBe(HttpStatusCode.Created); // plan 0006, Risk 5: no user-name character list
    }

    [Theory]
    [InlineData("AYSE@TEST.LOCAL")]
    [InlineData("  ayse@test.local  ")]
    [InlineData("Ayse@Test.Local")]
    public async Task ATakenEmail_IsRefused(string email)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var before = await UserCountAsync(connectionString);

        using var refused = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: email));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeOf(refused)).ShouldBe("email_taken");
        (await CreateUserApi.ErrorsOf(refused))["email"].ShouldBe(["Bu e-posta adresiyle bir kullanıcı zaten var."]);
        (await UserCountAsync(connectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task ATakenEmail_IsRefused_ByTheHandlersEmailCheck_Alone()
    {
        // spec 0006 VERIFY F-1 / review round 3 L-1: two Identity checks give the same answer as the
        // handler's own lookup — user-name uniqueness (user name = e-mail) and RequireUniqueEmail. The
        // existing user's user name differs from the e-mail and RequireUniqueEmail is off, so only the
        // handler's case-insensitive e-mail lookup can refuse.
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.Configure<IdentityOptions>(options => options.User.RequireUniqueEmail = false));
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var existing = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        await RenameUserDirectlyAsync(host, existing, "ayse.eski");
        var before = await UserCountAsync(connectionString);

        using var refused = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "Ayse@Test.Local"));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeOf(refused)).ShouldBe("email_taken");
        (await CreateUserApi.ErrorsOf(refused))["email"].ShouldBe(["Bu e-posta adresiyle bir kullanıcı zaten var."]);
        (await UserCountAsync(connectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task ADeactivatedUsersEmail_IsTaken()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var passive = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        await SetActiveDirectlyAsync(host, passive, isActive: false);

        using var refused = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "ayse@test.local"));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CreateUserApi.ErrorsOf(refused))["email"].ShouldBe(["Bu e-posta adresiyle bir kullanıcı zaten var."]);
    }

    [Fact]
    public async Task TwoConcurrentCreates_OfOneEmail_CreateOne()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var before = await UserCountAsync(connectionString);

        for (var round = 0; round < 5; round++)
        {
            var email = $"ayni{round}@test.local";
            var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
                CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: i % 2 == 0 ? email : email.ToUpperInvariant()))));
            try
            {
                responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
                foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
                {
                    refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
                    (await CodeOf(refused)).ShouldBe("email_taken");
                }
            }
            finally
            {
                foreach (var response in responses)
                {
                    response.Dispose();
                }
            }
        }

        (await UserCountAsync(connectionString)).ShouldBe(before + 5);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(5);
    }

    [Fact]
    public async Task ANewUser_IsNotInTheDemoList()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), "Development");
        using var client = host.CreateHttpsClient();
        var (adminToken, _) = await AuthClient.SignInAsync(client, "admin@demo.local", "Demo.2026!");

        var (_, _) = await CreateUserApi.CreateUserAsync(client, adminToken, "yeni.kisi@demo.local");

        using var demo = await AuthClient.GetWithTokenAsync(client, "/api/auth/demo-users", null);
        demo.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var list = JsonDocument.Parse(await demo.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var emails = list.RootElement.EnumerateArray().Select(u => u.GetProperty("email").GetString()).ToArray();
        emails.Length.ShouldBe(7);
        emails.ShouldNotContain("yeni.kisi@demo.local");
    }

    private static async Task RenameUserDirectlyAsync(AuthTestHost host, Guid userId, string userName)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        user.ShouldNotBeNull();
        (await users.SetUserNameAsync(user, userName)).Succeeded.ShouldBeTrue();
    }

    private static Task<long> UserCountAsync(string connectionString) =>
        RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM identity.\"user\"");
}

/// <summary>HTTP helpers for the spec 0006 create endpoint.</summary>
public static class CreateUserApi
{
    public static readonly string[] RequesterOnly = ["Requester"];

    public static object Body(
        string fullName = "Yeni Kişi", string email = "yeni.kisi@test.local", Guid? department = null, string[]? roles = null) =>
        new
        {
            fullName,
            email,
            departmentId = (department ?? UserAdminApi.Accounting).ToString(),
            roles = roles ?? RequesterOnly,
        };

    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, string? token, object body) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, UserAdminApi.UsersPath, token, body);

    public static async Task<JsonDocument> JsonOf(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>The created user's id and initial password; the response must be a 201.</summary>
    public static async Task<(Guid Id, string Password)> CreatedOf(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var body = await JsonOf(response);
        return (body.RootElement.GetProperty("id").GetGuid(), body.RootElement.GetProperty("initialPassword").GetString()!);
    }

    /// <summary>Creates a user as <paramref name="adminToken"/> and returns the id and initial password.</summary>
    public static async Task<(Guid Id, string Password)> CreateUserAsync(
        HttpClient client, string adminToken, string email, params string[] roles)
    {
        using var response = await CreateAsync(client, adminToken, Body(email: email, roles: roles.Length == 0 ? null : roles));
        return await CreatedOf(response);
    }

    public static async Task<Dictionary<string, string[]>> ErrorsOf(HttpResponseMessage response)
    {
        using var body = await JsonOf(response);
        return body.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

    /// <summary>
    /// Fails when <paramref name="text"/> holds <paramref name="secret"/> raw, JSON-escaped, or in any decoded
    /// string value (docs/conventions.md, Known traps: JSON escaping).
    /// </summary>
    public static void ShouldNotHold(string text, string secret)
    {
        text.ShouldNotContain(secret);
        text.ShouldNotContain(JsonEncodedText.Encode(secret, JavaScriptEncoder.Default).ToString());
        var trimmed = text.TrimStart();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            using var json = JsonDocument.Parse(text);
            Strings(json.RootElement).ShouldNotContain(v => v.Contains(secret, StringComparison.Ordinal));
        }
    }

    private static IEnumerable<string> Strings(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => [element.GetString()!],
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => Strings(p.Value).Append(p.Name)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(Strings),
        _ => [],
    };
}
