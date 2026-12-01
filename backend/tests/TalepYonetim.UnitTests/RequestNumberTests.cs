using Shouldly;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0004, R-5 / AC-7: the TLP-YYYY-NNNNNN format and the Turkish-time year.</summary>
public sealed class RequestNumberTests
{
    [Theory]
    [InlineData(2026, 1, "TLP-2026-000001")]
    [InlineData(2026, 42, "TLP-2026-000042")]
    [InlineData(2027, 999_999, "TLP-2027-999999")]
    public void ToString_PadsTheSequenceToSixDigits(int year, int sequence, string expected) =>
        new RequestNumber(year, sequence).ToString().ShouldBe(expected);

    [Fact]
    public void YearOf_TheLastMinuteOfTheYearInTurkey_IsThatYear()
    {
        // 31 December 23:59 in Istanbul (UTC+3) is 20:59 UTC
        RequestNumber.YearOf(new DateTimeOffset(2026, 12, 31, 20, 59, 0, TimeSpan.Zero)).ShouldBe(2026);
    }

    [Fact]
    public void YearOf_MidnightOfNewYearInTurkey_IsTheNewYear_ThoughItIsStillTheOldYearInUtc()
    {
        // 1 January 00:00 in Istanbul is 31 December 21:00 UTC
        RequestNumber.YearOf(new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero)).ShouldBe(2027);
    }

    [Fact]
    public void TryParse_ReadsWhatToStringWrites()
    {
        RequestNumber.TryParse("TLP-2026-000123", out var number).ShouldBeTrue();
        number.ShouldBe(new RequestNumber(2026, 123));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tlp-2026-000001")]
    [InlineData("TLP-2026-1")]
    [InlineData("TLP-2026-0000001")]
    [InlineData(" TLP-2026-000001")]
    [InlineData("TLP-2026-000000")]
    [InlineData("TLP-26-000001")]
    [InlineData("TLP-2026-00000a")]
    [InlineData("TLP-2026-٠٠٠٠٠١")] // non-ASCII digits are not a number
    [InlineData("TLP-2026-000001\n")] // .NET's $ would also match before a trailing newline
    public void TryParse_RefusesAnythingElse(string? text) =>
        RequestNumber.TryParse(text, out _).ShouldBeFalse();

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000)]
    public void Constructor_RefusesASequenceOutsideSixDigits(int sequence) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new RequestNumber(2026, sequence));
}
