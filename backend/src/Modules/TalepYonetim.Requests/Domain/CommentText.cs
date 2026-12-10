using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Domain;

/// <summary>What is wrong with a comment's text (spec 0012, R-2).</summary>
public enum CommentTextProblem
{
    /// <summary>Empty, or only white space.</summary>
    Empty,

    /// <summary>Longer than <see cref="CommentText.MaxLength"/> characters.</summary>
    TooLong,

    /// <summary>A control character other than a line break or a tab (as in a request's description, spec 0004).</summary>
    InvalidCharacter,
}

/// <summary>
/// Spec 0012, R-2: a comment is plain text of 1–2000 characters after trimming, counted as people count them
/// (Unicode code points, <see cref="TextLength"/>, the request description's rule). Line breaks are kept.
/// </summary>
public static class CommentText
{
    public const int MaxLength = 2000;

    /// <summary>The problem with <paramref name="text"/>, or <c>null</c> when it can be written.</summary>
    public static CommentTextProblem? Check(string? text)
    {
        var length = TextLength.Of(text);
        if (length == 0)
        {
            return CommentTextProblem.Empty;
        }

        if (length > MaxLength)
        {
            return CommentTextProblem.TooLong;
        }

        // PostgreSQL text refuses NUL: a field error, not a 500 (review 0004 round 1, L-4).
        return text!.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) ? CommentTextProblem.InvalidCharacter : null;
    }

    /// <summary>Whether an optional text (the resolution note) was left out: missing, empty or white space (G3).</summary>
    public static bool IsBlank(string? text) => TextLength.Of(text) == 0;
}
