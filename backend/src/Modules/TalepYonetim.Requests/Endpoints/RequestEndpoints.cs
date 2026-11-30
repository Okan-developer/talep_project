using System.Security.Claims;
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

    private static async Task<Results<Ok<RequestPageView>, ValidationProblem>> MineAsync(
        MyRequestsQuery query, ClaimsPrincipal principal, CancellationToken cancellationToken, int? page = null)
    {
        var requested = page ?? 1;
        if (requested < 1)
        {
            return Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["page"] = [InvalidPage] });
        }

        return TypedResults.Ok(await query.ExecuteAsync(requested, ActorOf(principal), cancellationToken));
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
