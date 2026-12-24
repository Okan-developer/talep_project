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
/// Spec 0010: "Birim Talepleri" needs <c>requests.view_unit</c>; assigning needs the request's unit to be the one
/// the user manages, which the handler checks against the database (R-1, R-4).
/// Spec 0011: "Bana Atanan İşler" needs <c>assignments.view_own</c>; moving the work on needs the user to be the
/// request's assignee, staff of its unit, which the handler checks against the database (R-4).
/// Spec 0020: claiming needs the user to be staff of the request's unit, which the handler checks the same way.
/// Spec 0023: releasing needs the user to be the request's assignee, staff of its unit, checked the same way.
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
        requests.MapGet("/unit", UnitAsync).WithName("GetUnitRequests").RequirePermission(Permissions.RequestsViewUnit);
        requests.MapGet("/{number}", DetailAsync).WithName("GetRequest");
        requests.MapGet("/{number}/assignable-staff", AssignableStaffAsync).WithName("GetAssignableStaff");
        requests.MapPost("/{number}/assignment", AssignAsync).WithName("AssignRequest");
        requests.MapPost("/{number}/claim", ClaimAsync).WithName("ClaimRequest");
        requests.MapPost("/{number}/release", ReleaseAsync).WithName("ReleaseRequest");
        requests.MapGet("/assigned-to-me", AssignedToMeAsync).WithName("GetAssignedToMe").RequirePermission(Permissions.AssignmentsViewOwn);
        requests.MapPost("/{number}/status", ChangeStatusAsync).WithName("ChangeRequestStatus");
        requests.MapPost("/{number}/comments", AddCommentAsync).WithName("AddRequestComment");
        return app;
    }

    private static async Task<Results<Created<RequestDetailView>, ValidationProblem>> CreateAsync(
        CreateRequestInput input, CreateRequestHandler handler, ActorResolver actors, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(input, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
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

        var filter = ReadFilter(status, search, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        return TypedResults.Ok(await query.ExecuteAsync(filter, requested, ActorResolver.Basic(principal), cancellationToken));
    }

    /// <summary>
    /// Spec 0009, R-7, spec 0013, R-7 and spec 0016, R-7: a list's status and search as the client sent them. An unknown status,
    /// a term over 100 characters or a NUL in it adds a field error to <paramref name="errors"/>; every status the
    /// API names is known, also one the list cannot hold (an empty result, spec 0013, R-7).
    /// </summary>
    private static RequestListFilter ReadFilter(string? status, string? search, Dictionary<string, string[]> errors)
    {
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
        if (TextLength.Of(term) > RequestListFilter.SearchMax)
        {
            errors["search"] = [ValidationMessages.TooLong(RequestListFilter.SearchMax)];
        }
        else if (term is not null && term.Contains('\0', StringComparison.Ordinal))
        {
            // PostgreSQL text refuses NUL: a field error, not a 500 (review 0009 round 1, L-1). Only NUL: any other
            // character is searched as typed (R-2; review 0009 round 2, L-1).
            errors["search"] = [ValidationMessages.InvalidCharacter];
        }

        return new RequestListFilter(statusFilter, string.IsNullOrEmpty(term) ? null : term);
    }

    /// <summary>
    /// Spec 0010, R-3 and spec 0016, R-1 / R-2 / R-7: one page of the requests of the unit the user manages, optionally
    /// of one status and matching a search term. An unknown status or a term over 100 characters is refused, also for
    /// a user who manages no unit: the answer does not depend on who asks (plan 0016, Risk 6). Spec 0017, R-8: the
    /// assignee is "unassigned" or a user id; anything else is refused the same way. A well-formed id of nobody in
    /// the unit is not an error: it matches nothing (R-7). Spec 0018, R-2 / R-3: the unit's staff hold the permission
    /// too and get the forwarded view; the status and the assignee are validated the same way and not applied there.
    /// </summary>
    private static async Task<Results<Ok<UnitRequestPageView>, ValidationProblem>> UnitAsync(
        UnitRequestsQuery query,
        ActorResolver actors,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken,
        int? page = null,
        string? status = null,
        string? search = null,
        string? assignee = null)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var requested = page ?? 1;
        if (requested < 1)
        {
            errors["page"] = [InvalidPage];
        }

        var filter = ReadFilter(status, search, errors);
        var assigneeFilter = ReadAssignee(assignee, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var actor = await actors.ResolveAsync(principal, cancellationToken);
        return TypedResults.Ok(await query.ExecuteAsync(filter, assigneeFilter, requested, actor, cancellationToken));
    }

    /// <summary>
    /// Spec 0017, R-8: the "Atanan" choice as the client sent it. Empty means every assignee; "unassigned" the
    /// requests with none; a user id in its 36-character form that person. Anything else adds a field error.
    /// </summary>
    private static UnitAssigneeFilter ReadAssignee(string? assignee, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrEmpty(assignee))
        {
            return UnitAssigneeFilter.Any;
        }

        if (string.Equals(assignee, UnitAssigneeFilter.UnassignedValue, StringComparison.Ordinal))
        {
            return UnitAssigneeFilter.Unassigned;
        }

        if (Guid.TryParseExact(assignee, "D", out var id))
        {
            return UnitAssigneeFilter.Person(id);
        }

        errors["assignee"] = [ValidationMessages.InvalidChoice];
        return UnitAssigneeFilter.Any;
    }

    private static async Task<Results<Ok<RequestDetailView>, ProblemHttpResult>> DetailAsync(
        string number, RequestDetailQuery query, ActorResolver actors, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var detail = await query.ExecuteAsync(number, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        return detail is not null ? TypedResults.Ok(detail) : NotFound();
    }

    /// <summary>Spec 0010, R-4: whom the request can be assigned to; only its unit's manager may ask.</summary>
    private static async Task<Results<Ok<IReadOnlyList<AssignableStaffView>>, ProblemHttpResult>> AssignableStaffAsync(
        string number, AssignableStaffQuery query, ActorResolver actors, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var outcome = await query.ExecuteAsync(number, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        return outcome.Staff is { } staff ? TypedResults.Ok(staff)
            : outcome.NotFound ? NotFound()
            : Problem(StatusCodes.Status403Forbidden, RequestErrors.NotAllowedTitle, RequestErrors.NotAllowed);
    }

    /// <summary>
    /// Spec 0020, R-1…R-4: a staff member of the request's unit claims it — the same answers as an assignment:
    /// the detail, 400 for the fields or the status, 403 for someone who sees it but is not its unit's staff,
    /// 404 for someone who does not see it, 409 when it changed since the screen read it.
    /// </summary>
    private static async Task<Results<Ok<RequestDetailView>, ValidationProblem, ProblemHttpResult>> ClaimAsync(
        string number,
        ClaimRequestInput input,
        ClaimRequestHandler handler,
        ActorResolver actors,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(number, input, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        if (outcome.Assigned is { } claimed)
        {
            return TypedResults.Ok(claimed);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors);
        }

        return outcome.NotFound ? NotFound()
            : outcome.Failure == RequestErrors.Changed ? Problem(StatusCodes.Status409Conflict, RequestErrors.ChangedTitle, RequestErrors.Changed)
            : Problem(StatusCodes.Status403Forbidden, RequestErrors.NotAllowedTitle, outcome.Failure!);
    }

    /// <summary>
    /// Spec 0023, R-1…R-4: the assignee gives the request back to its unit — the detail, 400 for the version or the
    /// status, 403 for someone who sees it but is not its assignee, 404 for someone who does not see it, 409 when it
    /// changed since the screen read it.
    /// </summary>
    private static async Task<Results<Ok<RequestDetailView>, ValidationProblem, ProblemHttpResult>> ReleaseAsync(
        string number,
        ReleaseRequestInput input,
        ReleaseRequestHandler handler,
        ActorResolver actors,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(number, input, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        if (outcome.Released is { } released)
        {
            return TypedResults.Ok(released);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors);
        }

        return outcome.NotFound ? NotFound()
            : outcome.Failure == RequestErrors.Changed ? Problem(StatusCodes.Status409Conflict, RequestErrors.ChangedTitle, RequestErrors.Changed)
            : Problem(StatusCodes.Status403Forbidden, RequestErrors.NotAllowedTitle, outcome.Failure!);
    }

    /// <summary>Spec 0010, R-4…R-7: assigns or reassigns the request.</summary>
    private static async Task<Results<Ok<RequestDetailView>, ValidationProblem, ProblemHttpResult>> AssignAsync(
        string number,
        AssignRequestInput input,
        AssignRequestHandler handler,
        ActorResolver actors,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(number, input, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        if (outcome.Assigned is { } assigned)
        {
            return TypedResults.Ok(assigned);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors);
        }

        return outcome.NotFound ? NotFound()
            : outcome.Failure == RequestErrors.Changed ? Problem(StatusCodes.Status409Conflict, RequestErrors.ChangedTitle, RequestErrors.Changed)
            : Problem(StatusCodes.Status403Forbidden, RequestErrors.NotAllowedTitle, outcome.Failure!);
    }

    /// <summary>
    /// Spec 0011, R-1 and spec 0013, R-1 / R-2 / R-7: one page of the requests assigned to the user now, optionally
    /// of one status and matching a search term. An unknown status or a term over 100 characters is refused.
    /// </summary>
    private static async Task<Results<Ok<AssignedRequestPageView>, ValidationProblem>> AssignedToMeAsync(
        AssignedToMeQuery query,
        ActorResolver actors,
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

        var filter = ReadFilter(status, search, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        return TypedResults.Ok(await query.ExecuteAsync(filter, requested, await actors.ResolveAsync(principal, cancellationToken), cancellationToken));
    }

    /// <summary>Spec 0011, R-2…R-6: the assignee moves the request on.</summary>
    private static async Task<Results<Ok<RequestDetailView>, ValidationProblem, ProblemHttpResult>> ChangeStatusAsync(
        string number,
        ChangeStatusInput input,
        ChangeStatusHandler handler,
        ActorResolver actors,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(number, input, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        if (outcome.Changed is { } changed)
        {
            return TypedResults.Ok(changed);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors);
        }

        return outcome.NotFound ? NotFound()
            : outcome.Failure == RequestErrors.Changed ? Problem(StatusCodes.Status409Conflict, RequestErrors.ChangedTitle, RequestErrors.Changed)
            : Problem(StatusCodes.Status403Forbidden, RequestErrors.NotAllowedTitle, outcome.Failure!);
    }

    /// <summary>Spec 0012, R-1…R-6: writes a comment or an internal note.</summary>
    private static async Task<Results<Ok<RequestDetailView>, ValidationProblem, ProblemHttpResult>> AddCommentAsync(
        string number,
        AddCommentInput input,
        AddCommentHandler handler,
        ActorResolver actors,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(number, input, await actors.ResolveAsync(principal, cancellationToken), cancellationToken);
        if (outcome.Added is { } added)
        {
            return TypedResults.Ok(added);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors);
        }

        return outcome.NotFound ? NotFound()
            : outcome.Failure == RequestErrors.CommentsClosed ? Problem(StatusCodes.Status400BadRequest, RequestErrors.CommentsClosedTitle, RequestErrors.CommentsClosed)
            : Problem(StatusCodes.Status403Forbidden, RequestErrors.NotAllowedTitle, outcome.Failure!);
    }

    private static ProblemHttpResult NotFound() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: NotFoundTitle,
            detail: NotFoundDetail,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = NotFoundCode });

    private static ProblemHttpResult Problem(int status, string title, Error error) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            detail: error.Message,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = error.Code });

    private static ValidationProblem Invalid(IDictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(
            errors,
            title: ValidationMessages.Title,
            detail: ValidationMessages.Detail,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = "validation_failed" });
}
