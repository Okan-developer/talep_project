using System.Security.Cryptography;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>
/// Spec 0006, R-5: the initial password of a created user — 16 characters of upper-case letters,
/// lower-case letters and digits, without the look-alikes <c>0 O 1 l I</c>. At least one character of
/// each class (plan 0006, Risk 4); the rest are drawn uniformly from the 57-character alphabet, so the
/// password carries about 93 bits. Only <see cref="RandomNumberGenerator"/> is used.
/// </summary>
public static class InitialPasswordGenerator
{
    public const int Length = 16;

    public const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const string Lower = "abcdefghijkmnopqrstuvwxyz";
    public const string Digits = "23456789";
    public const string Alphabet = Upper + Lower + Digits;

    public static string Generate()
    {
        var chars = new char[Length];
        chars[0] = Pick(Upper);
        chars[1] = Pick(Lower);
        chars[2] = Pick(Digits);
        for (var i = 3; i < Length; i++)
        {
            chars[i] = Pick(Alphabet);
        }

        // Fisher–Yates, so the guaranteed classes are not always at the start.
        for (var i = Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    private static char Pick(string set) => set[RandomNumberGenerator.GetInt32(set.Length)];
}
