using FluentValidation;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>
/// The field rules a user's name, department and roles share in the edit (spec 0005, R-4) and the
/// create form (spec 0006, R-2), plus the create form's e-mail rule. One definition, two validators.
/// </summary>
public static class UserFieldRules
{
    public const int NameMin = 2;
    public const int NameMax = 100;
    public const int EmailMax = 254;
    public const string NoRole = "En az bir rol seçin.";
    public const string InvalidEmail = "Geçerli bir e-posta adresi girin.";

    public static IRuleBuilderOptions<T, string?> ValidFullName<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .Must(v => TextLength.Of(v) > 0).WithMessage(ValidationMessages.RequiredField)
            .Must(v => TextLength.Of(v) >= NameMin).WithMessage(ValidationMessages.TooShort(NameMin))
            .Must(v => TextLength.Of(v) <= NameMax).WithMessage(ValidationMessages.TooLong(NameMax))
            .Must(v => !v!.Any(char.IsControl)).WithMessage(ValidationMessages.InvalidCharacter);

    public static IRuleBuilderOptions<T, string?> ValidDepartmentId<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField)
            .Must(v => Guid.TryParse(v, out _)).WithMessage(ValidationMessages.InvalidChoice);

    public static IRuleBuilderOptions<T, IReadOnlyList<string?>?> ValidRoles<T>(this IRuleBuilder<T, IReadOnlyList<string?>?> rule) =>
        rule
            .Must(v => v is { Count: > 0 }).WithMessage(NoRole)
            .Must(v => v!.All(Domain.Roles.IsKnown)).WithMessage(ValidationMessages.InvalidChoice);

    /// <summary>
    /// Spec 0006, R-2: required; trimmed; one <c>@</c> with a non-empty part on each side, at least one
    /// dot in the domain, no white space or control character; at most 254 characters. No domain rule.
    /// </summary>
    public static IRuleBuilderOptions<T, string?> ValidEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .Must(v => TextLength.Of(v) > 0).WithMessage(ValidationMessages.RequiredField)
            .Must(v => TextLength.Of(v) <= EmailMax).WithMessage(ValidationMessages.TooLong(EmailMax))
            .Must(v => IsEmail(v!.Trim())).WithMessage(InvalidEmail);

    public static bool IsEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != email.LastIndexOf('@') || at == email.Length - 1)
        {
            return false;
        }

        return email[(at + 1)..].Contains('.', StringComparison.Ordinal)
            && !email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));
    }
}
