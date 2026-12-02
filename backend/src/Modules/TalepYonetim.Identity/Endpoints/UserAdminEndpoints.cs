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
        admin.MapGet("/users/{id}", DetailAsync).WithName("GetUser");
        admin.MapGet("/departments", DepartmentsAsync).WithName("ListDepartments");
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

    private static async Task<Results<Ok<UserDetailView>, ProblemHttpResult>> DetailAsync(
        string id, UserDetailQuery query, CancellationToken cancellationToken)
    {
        var detail = Guid.TryParse(id, out var userId) ? await query.ExecuteAsync(userId, cancellationToken) : null;
        return detail is not null
            ? TypedResults.Ok(detail)
            : Problem(StatusCodes.Status404NotFound, UserAdminErrors.NotFoundTitle, UserAdminErrors.NotFound);
    }

    private static async Task<Ok<IReadOnlyList<DepartmentView>>> DepartmentsAsync(UserListQuery query, CancellationToken cancellationToken) =>
        TypedResults.Ok(await query.DepartmentsAsync(cancellationToken));

    internal static ValidationProblem Invalid(IDictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(
            errors,
            title: ValidationMessages.Title,
            detail: ValidationMessages.Detail,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = "validation_failed" });

    internal static ProblemHttpResult Problem(int status, string title, Error error) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            detail: error.Message,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = error.Code });
}
