using System.Globalization;
using FluentValidation;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>The password-change form as sent (spec 0007, R-4). Passwords are taken exactly as typed.</summary>
public sealed record ChangePasswordInput(string? CurrentPassword, string? NewPassword, string? NewPasswordConfirmation);

/// <summary>
/// Spec 0007, R-4: the shape rules of a new password. "Same as the current password" is checked by
/// the handler, after the current password is proven (plan 0007, R5).
/// </summary>
public sealed class ChangePasswordInputValidator : AbstractValidator<ChangePasswordInput>
{
    public const int MinLength = 10;
    public const int MaxLength = 128;
    public const string OnlySpaces = "Parola yalnızca boşluktan oluşamaz.";
    public const string ConfirmationMismatch = "Yeni parola ile tekrarı aynı değil.";

    public ChangePasswordInputValidator()
    {
        RuleFor(x => x.CurrentPassword).Must(v => !string.IsNullOrEmpty(v)).WithMessage(ValidationMessages.RequiredField);

        RuleFor(x => x.NewPassword).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrEmpty(v)).WithMessage(ValidationMessages.RequiredField)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(OnlySpaces)
            .Must(v => Length(v) >= MinLength).WithMessage(ValidationMessages.TooShort(MinLength))
            .Must(v => Length(v) <= MaxLength).WithMessage(ValidationMessages.TooLong(MaxLength));

        RuleFor(x => x.NewPasswordConfirmation).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrEmpty(v)).WithMessage(ValidationMessages.RequiredField)
            .Must((input, v) => string.Equals(v, input.NewPassword, StringComparison.Ordinal)).WithMessage(ConfirmationMismatch);
    }

    /// <summary>
    /// Characters as people see them (spec 0007, R-4, G2): text elements, not UTF-16 units; nothing is
    /// trimmed, a space is a character. A Turkish letter is one, typed precomposed or decomposed.
    /// </summary>
    public static int Length(string? password) =>
        password is null ? 0 : new StringInfo(password).LengthInTextElements;
}
