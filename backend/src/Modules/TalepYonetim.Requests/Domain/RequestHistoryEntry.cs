namespace TalepYonetim.Requests.Domain;

/// <summary>What a history line records (docs/domain.md: Geçmiş).</summary>
public enum HistoryKind
{
    /// <summary>Talep oluşturuldu.</summary>
    Created,

    /// <summary>"Atandı: &lt;personel&gt;" (spec 0010, R-6).</summary>
    Assigned,

    /// <summary>"Yeniden atandı: &lt;eski&gt; → &lt;yeni&gt;" (spec 0010, R-6).</summary>
    Reassigned,

    /// <summary>"İşleme alındı": Atandı → İşlemde (spec 0011, R-2).</summary>
    Started,

    /// <summary>"Tamamlandı": İşlemde → Tamamlandı (spec 0011, R-3).</summary>
    Completed,

    /// <summary>"Yorum eklendi": a comment or a resolution note; the text is not repeated (spec 0012, R-8).</summary>
    CommentAdded,

    /// <summary>"Dahili not eklendi": shown to IT roles only, like the note itself (spec 0012, R-4 / R-8).</summary>
    InternalNoteAdded,

    /// <summary>"Bırakıldı": the assignee gave the request back to its unit, Atandı → Birime İletildi (spec 0023, R-5).</summary>
    Released,
}

/// <summary>One line of a request's history, shown to its users (BR-14). Append-only.</summary>
public sealed class RequestHistoryEntry
{
    internal RequestHistoryEntry(Guid id, Guid requestId, DateTimeOffset occurredAt, Guid actorUserId, string actorName, HistoryKind kind, RequestStatus status, string? assigneeName = null, string? previousAssigneeName = null)
    {
        Id = id;
        RequestId = requestId;
        OccurredAt = occurredAt;
        ActorUserId = actorUserId;
        ActorName = actorName;
        Kind = kind;
        Status = status;
        AssigneeName = assigneeName;
        PreviousAssigneeName = previousAssigneeName;
    }

    public Guid Id { get; private init; }

    public Guid RequestId { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    public Guid ActorUserId { get; private init; }

    /// <summary>The actor's name when it happened (a later rename does not rewrite history).</summary>
    public string ActorName { get; private init; }

    public HistoryKind Kind { get; private init; }

    /// <summary>The request's status after this event.</summary>
    public RequestStatus Status { get; private init; }

    /// <summary>Assignment lines only: the new assignee's name when it happened.</summary>
    public string? AssigneeName { get; private init; }

    /// <summary>Reassignment lines only: the previous assignee's name when it happened.</summary>
    public string? PreviousAssigneeName { get; private init; }
}
