namespace TalepYonetim.Requests.Domain;

/// <summary>What a comment is (spec 0012, R-1 / R-4 / R-7).</summary>
public enum CommentKind
{
    /// <summary>A comment everyone who sees the request reads.</summary>
    Comment,

    /// <summary>"Dahili not": only IT roles read it, never the requester without one (R-4).</summary>
    InternalNote,

    /// <summary>"Çözüm notu": written by the assignee when completing; everyone who sees the request reads it (R-7).</summary>
    ResolutionNote,
}

/// <summary>Why <see cref="Request.AddComment"/> refused (spec 0012, R-4 / R-5).</summary>
public enum CommentRefusal
{
    /// <summary>The request is "Kapatıldı", "Reddedildi" or "İptal Edildi" (R-5).</summary>
    StatusClosed,

    /// <summary>An internal note from a user without an IT role (R-4).</summary>
    InternalNoteNotAllowed,
}

/// <summary>
/// One comment on a request (spec 0012). Append-only: it is never edited or removed (Q5), and keeps its author's name
/// as it was when written (G7).
/// </summary>
public sealed class RequestComment
{
    internal RequestComment(Guid id, Guid requestId, DateTimeOffset createdAt, Guid authorUserId, string authorName, CommentKind kind, string body)
    {
        Id = id;
        RequestId = requestId;
        CreatedAt = createdAt;
        AuthorUserId = authorUserId;
        AuthorName = authorName;
        Kind = kind;
        Body = body;
    }

    public Guid Id { get; private init; }

    public Guid RequestId { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public Guid AuthorUserId { get; private init; }

    /// <summary>The author's name when it was written (a later rename or deactivation does not rewrite it; G7).</summary>
    public string AuthorName { get; private init; }

    public CommentKind Kind { get; private init; }

    /// <summary>The trimmed text, line breaks kept; plain text, never HTML (R-2).</summary>
    public string Body { get; private init; }
}
