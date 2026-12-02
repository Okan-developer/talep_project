using Shouldly;
using TalepYonetim.Identity.Application;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0005, R-4 / AC-5: the field rules of a user edit.</summary>
public sealed class UpdateUserValidatorTests
{
    private static readonly UpdateUserInput Valid = new(
        "Ayşe Yılmaz", "019aa000-0000-7000-8000-000000000002", ["Requester"], "stamp-1");

    private readonly UpdateUserValidator _validator = new();

    [Fact]
    public void AValidEdit_HasNoErrors() => _validator.Validate(Valid).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void FullName_Boundaries(int length, bool valid) =>
        _validator.Validate(Valid with { FullName = new string('a', length) }).IsValid.ShouldBe(valid);

    [Fact]
    public void AHundredCharacterNameOfTurkishLetters_IsAccepted()
    {
        var name = string.Concat(Enumerable.Repeat("çşğİı", 20)); // 100 letters
        _validator.Validate(Valid with { FullName = name }).IsValid.ShouldBeTrue();
        _validator.Validate(Valid with { FullName = name + "ö" }).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankName_IsMissing(string? name) =>
        Message(Valid with { FullName = name }).ShouldBe(ValidationMessages.RequiredField);

    [Fact]
    public void SpacesAroundTheName_DoNotCount() =>
        Message(Valid with { FullName = "  a  " }).ShouldBe("En az 2 karakter olmalıdır.");

    [Fact]
    public void AControlCharacterInTheName_IsAFieldError() =>
        Message(Valid with { FullName = "Ayşe\u0000Yılmaz" }).ShouldBe(ValidationMessages.InvalidCharacter);

    [Theory]
    [InlineData(null, ValidationMessages.RequiredField)]
    [InlineData("", ValidationMessages.RequiredField)]
    [InlineData("muhasebe", ValidationMessages.InvalidChoice)]
    public void TheDepartment_IsRequiredAndAnId(string? department, string message) =>
        Message(Valid with { DepartmentId = department }).ShouldBe(message);

    [Fact]
    public void NoRole_IsRefused()
    {
        Message(Valid with { Roles = [] }).ShouldBe(UpdateUserValidator.NoRole);
        Message(Valid with { Roles = null }).ShouldBe(UpdateUserValidator.NoRole);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("admin")]
    [InlineData("")]
    [InlineData(null)]
    public void AnUnknownRole_IsRefused(string? role) =>
        Message(Valid with { Roles = ["Requester", role] }).ShouldBe(ValidationMessages.InvalidChoice);

    [Fact]
    public void TheVersion_IsRequired() =>
        Message(Valid with { Version = null }).ShouldBe(ValidationMessages.RequiredField);

    private string Message(UpdateUserInput input) => _validator.Validate(input).Errors.ShouldHaveSingleItem().ErrorMessage;
}
