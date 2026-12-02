using FluentValidation;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The new-request form as sent. Fields are strings so that a wrong value is a field error of its own
/// (spec 0004, AC-6) instead of an unreadable body. Anything else in the body — a requester, a status —
/// is not bound and so ignored (R-2).
/// </summary>
public sealed record CreateRequestInput(string? ItUnit, string? CategoryId, string? Priority, string? Title, string? Description);

/// <summary>Spec 0004, R-3: the shape rules of a new request. The category's unit is checked by the handler.</summary>
public sealed class CreateRequestValidator : AbstractValidator<CreateRequestInput>
{
    public const int TitleMin = 3;
    public const int TitleMax = 200;
    public const int DescriptionMin = 10;
    public const int DescriptionMax = 4000;

    public CreateRequestValidator()
    {
        RuleFor(x => x.ItUnit).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField)
            .Must(v => ContractNames.TryParse<ItUnit>(v, out _)).WithMessage(ValidationMessages.InvalidChoice);

        RuleFor(x => x.CategoryId).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField)
            .Must(v => Guid.TryParse(v, out _)).WithMessage(ValidationMessages.InvalidChoice);

        RuleFor(x => x.Priority).Cascade(CascadeMode.Stop)
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(ValidationMessages.RequiredField)
            .Must(v => ContractNames.TryParse<Priority>(v, out _)).WithMessage(ValidationMessages.InvalidChoice);

        TextRule(x => x.Title, TitleMin, TitleMax);
        TextRule(x => x.Description, DescriptionMin, DescriptionMax);
    }

    private void TextRule(System.Linq.Expressions.Expression<Func<CreateRequestInput, string?>> field, int minimum, int maximum) =>
        RuleFor(field).Cascade(CascadeMode.Stop)
            .Must(v => TextLength.Of(v) > 0).WithMessage(ValidationMessages.RequiredField)
            .Must(v => TextLength.Of(v) >= minimum).WithMessage(ValidationMessages.TooShort(minimum))
            .Must(v => TextLength.Of(v) <= maximum).WithMessage(ValidationMessages.TooLong(maximum))
            .Must(v => !HasControlCharacter(v!)).WithMessage(ValidationMessages.InvalidCharacter);

    // PostgreSQL text refuses NUL, so it must be a field error, not a 500 (review 0004 round 1, L-4). Line breaks
    // and tabs stay allowed: a description keeps its line breaks (R-8).
    private static bool HasControlCharacter(string text) =>
        text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'));
}
