using FluentValidation;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>
/// Spec 0002, R-3: both fields are required; a blank e-mail counts as missing, a password is taken as
/// typed. Moved from the endpoint to the validation mechanism of docs/security.md (backlog B-8, spec 0004).
/// </summary>
public sealed class LoginInputValidator : AbstractValidator<LoginInput>
{
    public LoginInputValidator()
    {
        RuleFor(x => x.Email).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField);
        RuleFor(x => x.Password).Must(v => !string.IsNullOrEmpty(v)).WithMessage(ValidationMessages.RequiredField);
    }
}
