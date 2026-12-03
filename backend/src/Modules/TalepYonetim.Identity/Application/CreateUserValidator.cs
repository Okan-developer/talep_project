using FluentValidation;

namespace TalepYonetim.Identity.Application;

/// <summary>The create form as sent (spec 0006, R-2).</summary>
public sealed record CreateUserInput(string? FullName, string? Email, string? DepartmentId, IReadOnlyList<string?>? Roles);

/// <summary>
/// Spec 0006, R-2 / AC-4: the shape rules of a new user — name, department and roles as in spec 0005,
/// R-4, plus the e-mail. The department's existence and the e-mail's uniqueness are checked by the handler.
/// </summary>
public sealed class CreateUserValidator : AbstractValidator<CreateUserInput>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.FullName).Cascade(CascadeMode.Stop).ValidFullName();
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop).ValidEmail();
        RuleFor(x => x.DepartmentId).Cascade(CascadeMode.Stop).ValidDepartmentId();
        RuleFor(x => x.Roles).Cascade(CascadeMode.Stop).ValidRoles();
    }
}
