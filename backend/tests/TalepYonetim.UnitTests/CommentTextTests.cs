using Shouldly;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0012, R-2 / AC-2: a comment is 1–2000 characters after trimming, counted as people count them.</summary>
public sealed class CommentTextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \n\t ")]
    public void EmptyOrWhiteSpace_IsEmpty(string? text) => CommentText.Check(text).ShouldBe(CommentTextProblem.Empty);

    [Fact]
    public void OneCharacter_AndTwoThousand_AreAccepted()
    {
        CommentText.Check("a").ShouldBeNull();
        CommentText.Check(new string('ş', 2000)).ShouldBeNull();
        CommentText.Check("  " + new string('a', 2000) + "  ").ShouldBeNull(); // trimmed first
    }

    [Fact]
    public void TwoThousandAndOne_IsTooLong() => CommentText.Check(new string('a', 2001)).ShouldBe(CommentTextProblem.TooLong);

    [Fact]
    public void ACharacterOutsideTheBasicPlane_CountsOnce()
    {
        var emoji = char.ConvertFromUtf32(0x1F600); // two UTF-16 units, one character
        CommentText.Check(string.Concat(Enumerable.Repeat(emoji, 2000))).ShouldBeNull();
        CommentText.Check(string.Concat(Enumerable.Repeat(emoji, 2001))).ShouldBe(CommentTextProblem.TooLong);
    }

    [Fact]
    public void LineBreaksAndTabs_AreKept_OtherControlCharacters_AreNot()
    {
        CommentText.Check("Birinci satır\r\nİkinci\tsatır").ShouldBeNull();
        CommentText.Check("a\u0000b").ShouldBe(CommentTextProblem.InvalidCharacter);
        CommentText.Check("a\u0007b").ShouldBe(CommentTextProblem.InvalidCharacter);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("  \n ", true)]
    [InlineData(" x ", false)]
    public void IsBlank_MeansLeftOut(string? text, bool blank) => CommentText.IsBlank(text).ShouldBe(blank);
}
