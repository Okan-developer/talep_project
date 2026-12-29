using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using TalepYonetim.Identity.Application;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Identity.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Endpoints;

/// <summary>Spec 0005: user administration. Every endpoint needs the Kullanıcı Yönetimi permission (R-1).</summary>
public static class UserAdminEndpoints
{
    public const string InvalidPage = "Sayfa numarası 1 ya da daha büyük olmalıdır.";

    public static IEndpointRouteBuilder MapUserAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").WithTags("UserAdmin").RequirePermission(Permissions.AdminUsers);

        admin.MapGet("/users", ListAsync).WithName("ListUsers");
        admin.MapPost("/users", CreateAsync).WithName("CreateUser"); // spec 0006
        admin.MapGet("/users/{id}", DetailAsync).WithName("GetUser");
        admin.MapGet("/departments", DepartmentsAsync).WithName("ListDepartments");
        admin.MapPut("/users/{id}", UpdateAsync).WithName("UpdateUser");
        admin.MapPost("/users/{id}/deactivate", DeactivateAsync).WithName("DeactivateUser");
        admin.MapPost("/users/{id}/activate", ActivateAsync).WithName("ActivateUser");
        return app;
    }

    private static async Task<Results<Ok<UserPageView>, ValidationProblem>> ListAsync(
        UserListQuery query,
        CancellationToken cancellationToken,
        string? search = null,
        string? departmentId = null,
        string? role = null,
        string? status = null,
        int? page = null)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        Guid? department = null;
        if (!string.IsNullOrEmpty(departmentId))
        {
            if (Guid.TryParse(departmentId, out var parsed))
            {
                department = parsed;
            }
            else
            {
                errors["departmentId"] = [ValidationMessages.InvalidChoice];
            }
        }

        if (!string.IsNullOrEmpty(role) && !Roles.IsKnown(role))
        {
            errors["role"] = [ValidationMessages.InvalidChoice];
        }

        bool? isActive = status switch
        {
            null or "" => null,
            "active" => true,
            "inactive" => false,
            _ => null,
        };
        if (!string.IsNullOrEmpty(status) && isActive is null)
        {
            errors["status"] = [ValidationMessages.InvalidChoice];
        }

        if (search is not null && search.Contains('\0', StringComparison.Ordinal))
        {
            // Spec 0028 (B-25): PostgreSQL text refuses NUL — a field error, not a 500. Only NUL: any other character is
            // searched as typed (S1), as in Taleplerim (review 0009 round 1 and 2, L-1).
            errors["search"] = [ValidationMessages.InvalidCharacter];
        }

        var requested = page ?? 1;
        if (requested < 1)
        {
            errors["page"] = [InvalidPage];
        }

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var filter = new UserListFilter(search, department, string.IsNullOrEmpty(role) ? null : role, isActive);
        return TypedResults.Ok(await query.ExecuteAsync(filter, requested, cancellationToken));
    }

    // spec 0006, R-5 / R-8: the only response that holds the initial password; never stored by a cache
    private static async Task<Results<Created<CreatedUserView>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateUserInput input, CreateUserHandler handler, ClaimsPrincipal principal, HttpContext http, CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(input, ActorOf(principal), cancellationToken);
        if (outcome.Created is { } created)
        {
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Headers.Pragma = "no-cache";
            return TypedResults.Created($"/api/admin/users/{created.Id}", created);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors, outcome.ErrorCode!);
        }

        return Problem(StatusCodes.Status403Forbidden, UserAdminErrors.NotAllowedTitle, outcome.Failure!);
    }

    private static async Task<Results<Ok<UserDetailView>, ProblemHttpResult>> DetailAsync(
        string id, UserDetailQuery query, CancellationToken cancellationToken)
    {
        var detail = Guid.TryParse(id, out var userId) ? await query.ExecuteAsync(userId, cancellationToken) : null;
        return detail is not null
            ? TypedResults.Ok(detail)
            : NotFound();
    }

    private static async Task<Results<Ok<UserDetailView>, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        string id, UpdateUserInput input, UpdateUserHandler handler, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        Guid.TryParse(id, out var userId)
            ? ToResult(await handler.HandleAsync(userId, input, ActorOf(principal), cancellationToken))
            : NotFound();

    private static Task<Results<Ok<UserDetailView>, ValidationProblem, ProblemHttpResult>> DeactivateAsync(
        string id, SetUserActiveInput input, SetUserActiveHandler handler, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        SetActiveAsync(id, activate: false, input, handler, principal, cancellationToken);

    private static Task<Results<Ok<UserDetailView>, ValidationProblem, ProblemHttpResult>> ActivateAsync(
        string id, SetUserActiveInput input, SetUserActiveHandler handler, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        SetActiveAsync(id, activate: true, input, handler, principal, cancellationToken);

    private static async Task<Results<Ok<UserDetailView>, ValidationProblem, ProblemHttpResult>> SetActiveAsync(
        string id, bool activate, SetUserActiveInput input, SetUserActiveHandler handler, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        Guid.TryParse(id, out var userId)
            ? ToResult(await handler.HandleAsync(userId, activate, input, ActorOf(principal), cancellationToken))
            : NotFound();

    private static Results<Ok<UserDetailView>, ValidationProblem, ProblemHttpResult> ToResult(UserWriteOutcome outcome)
    {
        if (outcome.User is { } user)
        {
            return TypedResults.Ok(user);
        }

        if (outcome.Errors is { } errors)
        {
            return Invalid(errors);
        }

        var error = outcome.Failure!;
        return error == UserAdminErrors.NotFound ? NotFound()
            : error == UserAdminErrors.NotAllowed ? Problem(StatusCodes.Status403Forbidden, UserAdminErrors.NotAllowedTitle, error)
            : error == UserAdminErrors.ConcurrentModification ? Problem(StatusCodes.Status409Conflict, UserAdminErrors.ConflictTitle, error)
            : Problem(StatusCodes.Status409Conflict, UserAdminErrors.RefusedTitle, error);
    }

    private static ProblemHttpResult NotFound() =>
        Problem(StatusCodes.Status404NotFound, UserAdminErrors.NotFoundTitle, UserAdminErrors.NotFound);

    private static Guid ActorOf(ClaimsPrincipal principal) => Guid.Parse(principal.FindFirstValue(UserClaims.UserId)!);

    private static async Task<Ok<IReadOnlyList<DepartmentView>>> DepartmentsAsync(UserListQuery query, CancellationToken cancellationToken) =>
        TypedResults.Ok(await query.DepartmentsAsync(cancellationToken));

    internal static ValidationProblem Invalid(IDictionary<string, string[]> errors, string code = "validation_failed") =>
        TypedResults.ValidationProblem(
            errors,
            title: ValidationMessages.Title,
            detail: ValidationMessages.Detail,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = code });

    internal static ProblemHttpResult Problem(int status, string title, Error error) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            detail: error.Message,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = error.Code });
}
