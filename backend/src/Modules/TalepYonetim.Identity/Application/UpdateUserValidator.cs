using FluentValidation;
using TalepYonetim.Identity.Domain;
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
    public const int NameMin = 2;
    public const int NameMax = 100;
    public const string NoRole = "En az bir rol seçin.";

    public UpdateUserValidator()
    {
        RuleFor(x => x.FullName).Cascade(CascadeMode.Stop)
            .Must(v => TextLength.Of(v) > 0).WithMessage(ValidationMessages.RequiredField)
            .Must(v => TextLength.Of(v) >= NameMin).WithMessage(ValidationMessages.TooShort(NameMin))
            .Must(v => TextLength.Of(v) <= NameMax).WithMessage(ValidationMessages.TooLong(NameMax))
            .Must(v => !v!.Any(char.IsControl)).WithMessage(ValidationMessages.InvalidCharacter);

        RuleFor(x => x.DepartmentId).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField)
            .Must(v => Guid.TryParse(v, out _)).WithMessage(ValidationMessages.InvalidChoice);

        RuleFor(x => x.Roles).Cascade(CascadeMode.Stop)
            .Must(v => v is { Count: > 0 }).WithMessage(NoRole)
            .Must(v => v!.All(Domain.Roles.IsKnown)).WithMessage(ValidationMessages.InvalidChoice);

        RuleFor(x => x.Version)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField);
    }
}
