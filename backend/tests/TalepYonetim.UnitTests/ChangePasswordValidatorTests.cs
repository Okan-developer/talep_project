using Shouldly;
using TalepYonetim.Identity.Application;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0007, R-4 / AC-5 (G2): the rules of a new password.</summary>
public sealed class ChangePasswordValidatorTests
{
    private static readonly ChangePasswordInput Valid = new("Eski.Parola1", "yeni-parola-1", "yeni-parola-1");

    private readonly ChangePasswordInputValidator _validator = new();

    private static ChangePasswordInput WithNew(string password) => Valid with { NewPassword = password, NewPasswordConfirmation = password };

    [Fact]
    public void AValidChange_HasNoErrors() =>
        _validator.Validate(Valid).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void NewPassword_Boundaries(int length, bool valid) =>
        _validator.Validate(WithNew(new string('a', length))).IsValid.ShouldBe(valid);

    [Fact]
    public void TurkishLetters_CountOneEach()
    {
        _validator.Validate(WithNew("çşğİıöüÇŞĞ")).IsValid.ShouldBeTrue(); // 10 letters
        _validator.Validate(WithNew("çşğİıöüÇŞ")).IsValid.ShouldBeFalse(); // 9 letters
        _validator.Validate(WithNew(string.Concat(Enumerable.Repeat("çşğİ", 32)))).IsValid.ShouldBeTrue(); // 128
        _validator.Validate(WithNew(string.Concat(Enumerable.Repeat("çşğİ", 32)) + "ı")).IsValid.ShouldBeFalse(); // 129
    }

    [Fact]
    public void ADecomposedTurkishLetter_CountsAsOne() =>
        ChangePasswordInputValidator.Length("ç").ShouldBe(1); // c + combining cedilla = ç

    [Fact]
    public void Spaces_AreCharacters_AndAreNotTrimmed()
    {
        _validator.Validate(WithNew("  abcdef  ")).IsValid.ShouldBeTrue(); // 10 with the spaces
        _validator.Validate(WithNew("iki kelime")).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void OnlySpaces_IsRejected()
    {
        var result = _validator.Validate(WithNew(new string(' ', 10)));
        result.IsValid.ShouldBeFalse();
        result.Errors.Single().ErrorMessage.ShouldBe(ChangePasswordInputValidator.OnlySpaces);
    }

    [Theory]
    [InlineData(null, "yeni-parola-1", "yeni-parola-1", "CurrentPassword")]
    [InlineData("", "yeni-parola-1", "yeni-parola-1", "CurrentPassword")]
    [InlineData("Eski.Parola1", "", "", "NewPassword")]
    [InlineData("Eski.Parola1", "yeni-parola-1", null, "NewPasswordConfirmation")]
    public void EmptyFields_AreRequired(string? current, string? next, string? confirmation, string field)
    {
        var result = _validator.Validate(new ChangePasswordInput(current, next, confirmation));
        result.Errors.ShouldContain(e => e.PropertyName == field && e.ErrorMessage == ValidationMessages.RequiredField);
    }

    [Fact]
    public void AConfirmationThatDiffers_IsRejected()
    {
        var result = _validator.Validate(Valid with { NewPasswordConfirmation = "yeni-parola-2" });
        result.Errors.Single().ErrorMessage.ShouldBe(ChangePasswordInputValidator.ConfirmationMismatch);
    }
}
