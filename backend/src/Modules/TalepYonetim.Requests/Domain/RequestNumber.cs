using System.Globalization;
using System.Text.RegularExpressions;

namespace TalepYonetim.Requests.Domain;

/// <summary>
/// The human-readable request key <c>TLP-YYYY-NNNNNN</c> (docs/domain.md: Talep No; spec 0004, R-5).
/// The year is the creation instant's year in Turkey; the sequence restarts at 1 every year.
/// </summary>
public readonly partial record struct RequestNumber
{
    public const int MaxSequence = 999_999;

    private static readonly TimeZoneInfo Turkey = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public RequestNumber(int year, int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxSequence);
        Year = year;
        Sequence = sequence;
    }

    public int Year { get; }

    public int Sequence { get; }

    /// <summary>The numbering year of <paramref name="instant"/>: its calendar year in Europe/Istanbul.</summary>
    public static int YearOf(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Turkey).Year;

    /// <summary>Reads <c>TLP-YYYY-NNNNNN</c>; anything else (other case, spacing, sequence 0) is not a number.</summary>
    public static bool TryParse(string? text, out RequestNumber number)
    {
        number = default;
        if (text is null)
        {
            return false;
        }

        var match = Pattern().Match(text);
        if (!match.Success)
        {
            return false;
        }

        var year = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var sequence = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        if (year < 1 || sequence < 1)
        {
            return false;
        }

        number = new RequestNumber(year, sequence);
        return true;
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"TLP-{Year:D4}-{Sequence:D6}");

    // [0-9], not \d: .NET's \d also matches non-ASCII digits; \z, not $: $ also matches before a trailing \n
    [GeneratedRegex(@"^TLP-([0-9]{4})-([0-9]{6})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
