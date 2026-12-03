using System.Security.Claims;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using TalepYonetim.Identity.Application;
using TalepYonetim.Identity.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Endpoints;

public static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";
    public const string RefreshCookie = "talep_refresh";
    private const string CookiePath = "/api/auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app, bool isDevelopment)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        auth.MapPost("/login", LoginAsync)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimitPolicy);

        auth.MapPost("/refresh", RefreshAsync)
            .WithName("RefreshSession")
            .AllowAnonymous();

        auth.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .AllowAnonymous();

        auth.MapGet("/me", (ClaimsPrincipal principal) => TypedResults.Ok(CurrentUserQuery.From(principal)))
            .WithName("GetCurrentUser")
            .RequireAuthorization();

        // spec 0007, R-3: the signed-in user's own current record
        auth.MapGet("/profile", ProfileAsync)
            .WithName("GetProfile")
            .RequireAuthorization();

        // spec 0007, R-4…R-6: under /api/auth so the refresh cookie arrives and the current session is kept
        auth.MapPost("/password", ChangePasswordAsync)
            .WithName("ChangePassword")
            .RequireAuthorization()
            .WithMetadata(new AllowPendingPasswordChangeAttribute()); // spec 0006, R-6: the one way out of the gate

        // Outside Development the endpoint exists only to answer "not found" (spec 0002, R-5 / AC-1):
        // without it the fallback policy would answer 401 instead.
        auth.MapGet(
                "/demo-users",
                (DemoUserListQuery query, CancellationToken cancellationToken) => DemoUsersListAsync(query, isDevelopment, cancellationToken))
            .WithName("GetDemoUsers")
            .AllowAnonymous();

        return app;
    }

    private static async Task<Results<Ok<AuthSession>, ValidationProblem, ProblemHttpResult>> LoginAsync(
        LoginInput input, LoginHandler handler, IValidator<LoginInput> validator, HttpContext http, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal);
            return TypedResults.ValidationProblem(
                errors,
                title: ValidationMessages.Title,
                detail: ValidationMessages.Detail,
                extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = "validation_failed" });
        }

        var result = await handler.HandleAsync(input, cancellationToken);
        if (!result.IsSuccess)
        {
            return Problem(StatusCodes.Status401Unauthorized, AuthErrors.LoginFailedTitle, result.Error!);
        }

        WriteRefreshCookie(http, result.Value);
        return TypedResults.Ok(result.Value.Session);
    }

    private static async Task<Results<Ok<AuthSession>, ProblemHttpResult>> RefreshAsync(
        RefreshHandler handler, HttpContext http, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(http.Request.Cookies[RefreshCookie], cancellationToken);
        if (!result.IsSuccess)
        {
            ClearRefreshCookie(http);
            return Problem(StatusCodes.Status401Unauthorized, AuthErrors.SessionEndedTitle, result.Error!);
        }

        WriteRefreshCookie(http, result.Value);
        return TypedResults.Ok(result.Value.Session);
    }

    // Not bound to RequestAborted: the browser gives up on logout after 10 s, and a client that stops
    // waiting must not cancel the revocation half-way (review 0002 round 2, M-1). The database
    // command timeout still bounds the work.
    private static async Task<NoContent> LogoutAsync(LogoutHandler handler, HttpContext http)
    {
        await handler.HandleAsync(http.Request.Cookies[RefreshCookie], CancellationToken.None);
        ClearRefreshCookie(http);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<ProfileView>, NotFound>> ProfileAsync(
        ClaimsPrincipal principal, ProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await query.FindAsync(CurrentUserQuery.From(principal).Id, cancellationToken);
        return profile is null ? TypedResults.NotFound() : TypedResults.Ok(profile);
    }

    private static async Task<Results<NoContent, ValidationProblem>> ChangePasswordAsync(
        ChangePasswordInput input, ClaimsPrincipal principal, ChangePasswordHandler handler, HttpContext http, CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(
            input, CurrentUserQuery.From(principal).Id, http.Request.Cookies[RefreshCookie], cancellationToken);
        if (!outcome.Succeeded)
        {
            return TypedResults.ValidationProblem(
                outcome.Errors!,
                title: ValidationMessages.Title,
                detail: ValidationMessages.Detail,
                extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = outcome.Code });
        }

        return TypedResults.NoContent();
    }

    // spec 0005, R-10: read from the database, so an administrator's changes show and deactivated users do not
    private static async Task<Results<Ok<IReadOnlyList<DemoUserView>>, NotFound>> DemoUsersListAsync(
        DemoUserListQuery query, bool isDevelopment, CancellationToken cancellationToken) =>
        isDevelopment
            ? TypedResults.Ok(await query.ExecuteAsync(cancellationToken))
            : TypedResults.NotFound();

    private static ProblemHttpResult Problem(int status, string title, Error error) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            detail: error.Message,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = error.Code });

    private static void WriteRefreshCookie(HttpContext http, IssuedSession issued) =>
        http.Response.Cookies.Append(RefreshCookie, issued.RefreshToken, CookieOptions(issued.RefreshExpiresAt));

    private static void ClearRefreshCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, CookieOptions(null));

    // docs/security.md, AuthN: httpOnly + Secure + SameSite=Strict, sent only to the auth endpoints.
    private static CookieOptions CookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = CookiePath,
        Expires = expires,
        IsEssential = true,
    };
}
