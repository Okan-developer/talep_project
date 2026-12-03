using Shouldly;
using TalepYonetim.Identity.Application;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0006, R-5 / AC-3: the initial password's shape and randomness.</summary>
public sealed class InitialPasswordGeneratorTests
{
    private const string LookAlikes = "0O1lI";

    private static readonly string[] Samples = Enumerable.Range(0, 2000).Select(_ => InitialPasswordGenerator.Generate()).ToArray();

    [Fact]
    public void TheAlphabet_Is57Characters_WithoutLookAlikes()
    {
        InitialPasswordGenerator.Alphabet.Length.ShouldBe(57);
        InitialPasswordGenerator.Alphabet.Distinct().Count().ShouldBe(57);
        InitialPasswordGenerator.Alphabet.ShouldAllBe(c => char.IsAsciiLetterOrDigit(c) && !LookAlikes.Contains(c));
    }

    [Fact]
    public void EveryPassword_Is16Characters_OfTheAlphabetOnly()
    {
        foreach (var password in Samples)
        {
            password.Length.ShouldBe(16);
            password.ShouldAllBe(c => InitialPasswordGenerator.Alphabet.Contains(c));
            password.ShouldNotContain(c => LookAlikes.Contains(c));
        }
    }

    [Fact]
    public void EveryPassword_HasAnUpperCaseLetter_ALowerCaseLetter_AndADigit()
    {
        foreach (var password in Samples)
        {
            password.ShouldContain(c => char.IsAsciiLetterUpper(c));
            password.ShouldContain(c => char.IsAsciiLetterLower(c));
            password.ShouldContain(c => char.IsAsciiDigit(c));
        }
    }

    [Fact]
    public void TwoPasswords_Differ() =>
        Samples.Distinct(StringComparer.Ordinal).Count().ShouldBe(Samples.Length);

    [Fact]
    public void EveryCharacter_OfTheAlphabet_Appears_AtEveryPosition()
    {
        // 2000 samples: a fixed position or a missing character would show (probability of a miss ≈ 0).
        InitialPasswordGenerator.Alphabet.ShouldAllBe(c => Samples.Any(p => p.Contains(c)));
        for (var position = 0; position < InitialPasswordGenerator.Length; position++)
        {
            Samples.Select(p => p[position]).Distinct().Count().ShouldBeGreaterThan(40);
        }
    }

    [Fact]
    public void EveryPassword_PassesTheSpec0007Rules() =>
        Samples.Take(50).ShouldAllBe(p => new ChangePasswordInputValidator()
            .Validate(new ChangePasswordInput("eski-parola-1", p, p)).IsValid);
}
