namespace TalepYonetim.SharedKernel;

/// <summary>An expected business failure: a stable code plus a Turkish user-facing message.</summary>
public sealed record Error(string Code, string Message);

/// <summary>Outcome of an operation whose failure is expected (docs/conventions.md, Error handling).</summary>
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T value)
    {
        _value = value;
        IsSuccess = true;
    }

    private Result(Error error)
    {
        Error = error;
        IsSuccess = false;
    }

    public bool IsSuccess { get; }

    public Error? Error { get; }

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    internal static Result<T> CreateSuccess(T value) => new(value);

    internal static Result<T> CreateFailure(Error error) => new(error);
}

public static class Result
{
    public static Result<T> Success<T>(T value) => Result<T>.CreateSuccess(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.CreateFailure(error);
}

/// <summary>
/// Turkish validation texts every module's endpoints share (docs/conventions.md, Language: one message
/// catalogue). The Api's ErrorCatalog uses the same texts for a framework 400.
/// </summary>
public static class ValidationMessages
{
    public const string Title = "Geçersiz istek";

    public const string Detail = "İstekteki bilgiler doğrulanamadı.";

    /// <summary>A required field is missing.</summary>
    public const string RequiredField = "Bu alan zorunludur.";

    /// <summary>The value is not one of the offered choices.</summary>
    public const string InvalidChoice = "Geçerli bir seçim yapın.";

    /// <summary>A text shorter than <paramref name="minimum"/> characters.</summary>
    public static string TooShort(int minimum) => $"En az {minimum} karakter olmalıdır.";

    /// <summary>A text longer than <paramref name="maximum"/> characters.</summary>
    public static string TooLong(int maximum) => $"En fazla {maximum} karakter olabilir.";

    /// <summary>A text holding a control character other than a line break or a tab (review 0004 round 1, L-4).</summary>
    public const string InvalidCharacter = "Bu alanda kullanılamayan bir karakter var.";
}

/// <summary>Text length as people count it: Unicode code points, after trimming (spec 0004, R-3).</summary>
public static class TextLength
{
    public static int Of(string? text) => text is null ? 0 : text.Trim().EnumerateRunes().Count();
}

/// <summary>ProblemDetails extension names shared by every module's endpoints.</summary>
public static class ProblemExtensions
{
    /// <summary>The stable code of a business <see cref="Error"/>; its presence keeps the error's own Turkish text.</summary>
    public const string Code = "code";
}
