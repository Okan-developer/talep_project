using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Application;
using TalepYonetim.Requests.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Endpoints;

/// <summary>
/// Spec 0004. Every signed-in user may create a request and read their own (R-2, R-7, R-8): no
/// permission beyond the fallback policy; what a user sees is decided by <see cref="RequestVisibility"/>.
/// </summary>
public static class RequestEndpoints
{
    public const string NotFoundCode = "request_not_found";
    public const string NotFoundTitle = "Talep bulunamadı";
    public const string NotFoundDetail = "Talep bulunamadı.";
    public const string InvalidPage = "Sayfa numarası 1 ya da daha büyük olmalıdır.";

    /// <summary>
    /// The status names exactly as the API writes them (camelCase, e.g. <c>pendingApproval</c>). Not
    /// <c>Enum.TryParse</c>: it would take numbers ("1") and any letter case (plan 0009, Risk 5).
    /// </summary>
    private static readonly Dictionary<string, RequestStatus> StatusNames = Enum.GetValues<RequestStatus>()
        .ToDictionary(s => JsonNamingPolicy.CamelCase.ConvertName(s.ToString()), s => s, StringComparer.Ordinal);

    public static IEndpointRouteBuilder MapRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var requests = app.MapGroup("/api/requests").WithTags("Requests");

        requests.MapPost("/", CreateAsync).WithName("CreateRequest");
        requests.MapGet("/mine", MineAsync).WithName("GetMyRequests");
        requests.MapGet("/{number}", DetailAsync).WithName("GetRequest");
        return app;
    }

    private static async Task<Results<Created<RequestDetailView>, ValidationProblem>> CreateAsync(
        CreateRequestInput input, CreateRequestHandler handler, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(input, ActorOf(principal), cancellationToken);
        return outcome.Created is { } created
            ? TypedResults.Created($"/api/requests/{created.Number}", created)
            : Invalid(outcome.Errors!);
    }

    /// <summary>
    /// Spec 0004, R-7 and spec 0009, R-1 / R-2 / R-7: one page of the user's own requests, optionally of one
    /// status and matching a search term. An unknown status or a term over 100 characters is refused.
    /// </summary>
    private static async Task<Results<Ok<RequestPageView>, ValidationProblem>> MineAsync(
        MyRequestsQuery query,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken,
        int? page = null,
        string? status = null,
        string? search = null)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var requested = page ?? 1;
        if (requested < 1)
        {
            errors["page"] = [InvalidPage];
        }

        RequestStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(status))
        {
            if (StatusNames.TryGetValue(status, out var known))
            {
                statusFilter = known;
            }
            else
            {
                errors["status"] = [ValidationMessages.InvalidChoice];
            }
        }

        var term = search?.Trim();
        if (TextLength.Of(term) > MyRequestsQuery.SearchMax)
        {
            errors["search"] = [ValidationMessages.TooLong(MyRequestsQuery.SearchMax)];
        }
        else if (term is not null && term.Contains('\0', StringComparison.Ordinal))
        {
            // PostgreSQL text refuses NUL: a field error, not a 500 (review 0009 round 1, L-1). Only NUL: any other
            // character is searched as typed (R-2; review 0009 round 2, L-1).
            errors["search"] = [ValidationMessages.InvalidCharacter];
        }

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var filter = new MyRequestsFilter(statusFilter, string.IsNullOrEmpty(term) ? null : term);
        return TypedResults.Ok(await query.ExecuteAsync(filter, requested, ActorOf(principal), cancellationToken));
    }

    private static async Task<Results<Ok<RequestDetailView>, ProblemHttpResult>> DetailAsync(
        string number, RequestDetailQuery query, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var detail = await query.ExecuteAsync(number, ActorOf(principal), cancellationToken);
        return detail is not null
            ? TypedResults.Ok(detail)
            : TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: NotFoundTitle,
                detail: NotFoundDetail,
                extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = NotFoundCode });
    }

    private static ValidationProblem Invalid(IDictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(
            errors,
            title: ValidationMessages.Title,
            detail: ValidationMessages.Detail,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = "validation_failed" });

    private static Actor ActorOf(ClaimsPrincipal principal) => new(
        Guid.Parse(principal.FindFirstValue(UserClaims.UserId)!),
        principal.FindFirstValue(UserClaims.FullName) ?? string.Empty);
}
