using Shouldly;
using TalepYonetim.Identity.Application;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0006, R-2 / AC-4: the field rules of a new user.</summary>
public sealed class CreateUserValidatorTests
{
    private static readonly CreateUserInput Valid = new(
        "Ayşe Yılmaz", "ayse.yilmaz@demo.local", "019aa000-0000-7000-8000-000000000002", ["Requester"]);

    private readonly CreateUserValidator _validator = new();

    [Fact]
    public void AValidUser_HasNoErrors() => _validator.Validate(Valid).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void FullName_Boundaries(int length, bool valid) =>
        _validator.Validate(Valid with { FullName = new string('a', length) }).IsValid.ShouldBe(valid);

    [Fact]
    public void TurkishNames_CountLetters()
    {
        _validator.Validate(Valid with { FullName = "Çi" }).IsValid.ShouldBeTrue();
        var name = string.Concat(Enumerable.Repeat("çşğİı", 20)); // 100 letters
        _validator.Validate(Valid with { FullName = name }).IsValid.ShouldBeTrue();
        _validator.Validate(Valid with { FullName = name + "ö" }).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankName_IsMissing(string? name) =>
        Message(Valid with { FullName = name }, "FullName").ShouldBe(ValidationMessages.RequiredField);

    [Theory]
    [InlineData(null, ValidationMessages.RequiredField)]
    [InlineData("", ValidationMessages.RequiredField)]
    [InlineData("   ", ValidationMessages.RequiredField)]
    [InlineData("ayse.demo.local", UserFieldRules.InvalidEmail)] // no @
    [InlineData("@demo.local", UserFieldRules.InvalidEmail)] // nothing before @
    [InlineData("ayse@", UserFieldRules.InvalidEmail)] // nothing after @
    [InlineData("ayse@demo", UserFieldRules.InvalidEmail)] // no dot in the domain
    [InlineData("ayse@x@demo.local", UserFieldRules.InvalidEmail)] // two @
    [InlineData("ayse yilmaz@demo.local", UserFieldRules.InvalidEmail)] // a space
    [InlineData("ayse\t@demo.local", UserFieldRules.InvalidEmail)] // a tab
    public void AnInvalidEmail_IsRefused(string? email, string message) =>
        Message(Valid with { Email = email }, "Email").ShouldBe(message);

    [Theory]
    [InlineData("  ayse@demo.local  ")] // trimmed
    [InlineData("Yeni.Kisi@Demo.Local")]
    [InlineData("çağla.öz@şirket.com.tr")] // no domain rule; Turkish letters are fine
    [InlineData("o'brien+test@demo.local")]
    public void AValidEmail_IsAccepted(string email) =>
        _validator.Validate(Valid with { Email = email }).IsValid.ShouldBeTrue();

    [Fact]
    public void Email_Boundaries_AreAt254Characters()
    {
        var domain = "@" + new string('d', 60) + ".local"; // 67 characters
        var at254 = new string('a', 254 - domain.Length) + domain;
        at254.Length.ShouldBe(254);

        _validator.Validate(Valid with { Email = at254 }).IsValid.ShouldBeTrue();
        _validator.Validate(Valid with { Email = "  " + at254 + "  " }).IsValid.ShouldBeTrue(); // counted after trimming
        Message(Valid with { Email = "a" + at254 }, "Email").ShouldBe(ValidationMessages.TooLong(254));
    }

    [Theory]
    [InlineData(null, ValidationMessages.RequiredField)]
    [InlineData("", ValidationMessages.RequiredField)]
    [InlineData("muhasebe", ValidationMessages.InvalidChoice)]
    public void AMissingOrMalformedDepartment_IsRefused(string? department, string message) =>
        Message(Valid with { DepartmentId = department }, "DepartmentId").ShouldBe(message);

    [Fact]
    public void Roles_AtLeastOne_AllKnown()
    {
        Message(Valid with { Roles = [] }, "Roles").ShouldBe(UserFieldRules.NoRole);
        Message(Valid with { Roles = null }, "Roles").ShouldBe(UserFieldRules.NoRole);
        Message(Valid with { Roles = ["Owner"] }, "Roles").ShouldBe(ValidationMessages.InvalidChoice);
        Message(Valid with { Roles = ["Requester", null] }, "Roles").ShouldBe(ValidationMessages.InvalidChoice);
        _validator.Validate(Valid with { Roles = ["Admin", "Requester", "ItUnitManager"] }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void EveryInvalidField_IsReported_AtOnce()
    {
        var result = _validator.Validate(new CreateUserInput("", "x", null, []));

        result.Errors.Select(e => e.PropertyName).ShouldBe(["FullName", "Email", "DepartmentId", "Roles"], ignoreOrder: true);
    }

    private string Message(CreateUserInput input, string property) =>
        _validator.Validate(input).Errors.Single(e => e.PropertyName == property).ErrorMessage;
}
