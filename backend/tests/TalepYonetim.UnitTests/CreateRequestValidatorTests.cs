using Shouldly;
using TalepYonetim.Requests.Application;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0004, R-3 / AC-5 / AC-6: the field rules of a new request.</summary>
public sealed class CreateRequestValidatorTests
{
    private static readonly CreateRequestInput Valid = new(
        "software", "019ad000-0000-7000-8000-000000000101", "medium", "Yazıcı çalışmıyor", "Üçüncü kattaki yazıcı kağıt sıkıştırıyor.");

    private readonly CreateRequestValidator _validator = new();

    [Fact]
    public void AValidRequest_HasNoErrors() =>
        _validator.Validate(Valid).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Title_Boundaries(int length, bool valid) =>
        _validator.Validate(Valid with { Title = new string('a', length) }).IsValid.ShouldBe(valid);

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(4000, true)]
    [InlineData(4001, false)]
    public void Description_Boundaries(int length, bool valid) =>
        _validator.Validate(Valid with { Description = new string('a', length) }).IsValid.ShouldBe(valid);

    [Fact]
    public void ATwoHundredCharacterTitleOfTurkishLetters_IsAccepted()
    {
        var title = string.Concat(Enumerable.Repeat("çşğİ", 50)); // 200 letters
        _validator.Validate(Valid with { Title = title }).IsValid.ShouldBeTrue();
        _validator.Validate(Valid with { Title = title + "ı" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void LeadingAndTrailingSpaces_DoNotCount()
    {
        _validator.Validate(Valid with { Title = "  ab  " }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid with { Title = "   abc   " }).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EveryField_IsRequired_AndBlankIsMissing(string? blank)
    {
        var result = _validator.Validate(new CreateRequestInput(blank, blank, blank, blank, blank));

        result.Errors.Select(e => e.PropertyName).Distinct().Order(StringComparer.Ordinal)
            .ShouldBe(["CategoryId", "Description", "ItUnit", "Priority", "Title"]);
        result.Errors.ShouldAllBe(e => e.ErrorMessage == ValidationMessages.RequiredField);
    }

    [Theory]
    [InlineData("Software")]
    [InlineData("SOFTWARE")]
    [InlineData("0")]
    [InlineData("network")]
    public void ItUnit_MustBeAContractName(string unit) =>
        Message(Valid with { ItUnit = unit }).ShouldBe(ValidationMessages.InvalidChoice);

    [Theory]
    [InlineData("Medium")]
    [InlineData("urgent")]
    [InlineData("1")]
    public void Priority_MustBeAContractName(string priority) =>
        Message(Valid with { Priority = priority }).ShouldBe(ValidationMessages.InvalidChoice);

    [Fact]
    public void CategoryId_MustBeAnId() =>
        Message(Valid with { CategoryId = "hata-bildirimi" }).ShouldBe(ValidationMessages.InvalidChoice);

    [Fact]
    public void LengthMessages_NameTheLimit()
    {
        Message(Valid with { Title = "ab" }).ShouldBe("En az 3 karakter olmalıdır.");
        Message(Valid with { Title = new string('a', 201) }).ShouldBe("En fazla 200 karakter olabilir.");
    }

    [Theory]
    [InlineData("Yazıcı\u0000arızası")]
    [InlineData("Yazıcı\u0007arızası")]
    [InlineData("Yazıcı\u001Barızası")]
    public void AControlCharacter_IsAFieldError(string title) =>
        Message(Valid with { Title = title }).ShouldBe(ValidationMessages.InvalidCharacter);

    [Fact]
    public void LineBreaksAndTabs_AreAllowedInTheDescription() =>
        _validator.Validate(Valid with { Description = "Üçüncü kat\r\n\tyazıcı kağıt sıkıştırıyor." }).IsValid.ShouldBeTrue();

    private string Message(CreateRequestInput input) => _validator.Validate(input).Errors.ShouldHaveSingleItem().ErrorMessage;
}
