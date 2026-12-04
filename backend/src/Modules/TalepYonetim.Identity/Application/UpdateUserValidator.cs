using FluentValidation;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>
/// The edit form as sent (spec 0005, R-4). The e-mail is not a field: one sent in the body is not bound
/// and so ignored. <paramref name="Version"/> is the version the edit page was opened with.
/// </summary>
public sealed record UpdateUserInput(string? FullName, string? DepartmentId, IReadOnlyList<string?>? Roles, string? Version);

/// <summary>A deactivation or reactivation, with the version the edit page was opened with (spec 0005, R-5).</summary>
public sealed record SetUserActiveInput(string? Version);

/// <summary>Spec 0005, R-4 / AC-5: the shape rules of an edit. The department's existence is checked by the handler.</summary>
public sealed class UpdateUserValidator : AbstractValidator<UpdateUserInput>
{
    public const int NameMin = UserFieldRules.NameMin;
    public const int NameMax = UserFieldRules.NameMax;
    public const string NoRole = UserFieldRules.NoRole;

    public UpdateUserValidator()
    {
        RuleFor(x => x.FullName).Cascade(CascadeMode.Stop).ValidFullName();
        RuleFor(x => x.DepartmentId).Cascade(CascadeMode.Stop).ValidDepartmentId();
        RuleFor(x => x.Roles).Cascade(CascadeMode.Stop).ValidRoles();

        RuleFor(x => x.Version)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField);
    }
}
