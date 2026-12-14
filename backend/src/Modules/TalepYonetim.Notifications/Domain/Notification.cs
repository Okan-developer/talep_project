namespace TalepYonetim.Notifications.Domain;

/// <summary>
/// One notification for one recipient (docs/domain.md, BR-15; spec 0015, R-1, R-3). It carries the event's text (its
/// <see cref="Kind"/>), the request's number and title and the actor's name as they were at the event, and nothing
/// else of the request. Starts unread; once read it stays read (R-8).
/// </summary>
public sealed class Notification
{
    public Notification(
        Guid id,
        Guid recipientId,
        NotificationKind kind,
        Guid requestId,
        string requestNumber,
        string requestTitle,
        string actorName,
        DateTimeOffset occurredAt)
    {
        Id = id;
        RecipientId = recipientId;
        Kind = kind;
        RequestId = requestId;
        RequestNumber = requestNumber;
        RequestTitle = requestTitle;
        ActorName = actorName;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private init; }

    /// <summary>The one user who sees, counts and marks this notification (R-4).</summary>
    public Guid RecipientId { get; private init; }

    public NotificationKind Kind { get; private init; }

    public Guid RequestId { get; private init; }

    /// <summary>Talep No, e.g. <c>TLP-2026-000001</c>.</summary>
    public string RequestNumber { get; private init; }

    public string RequestTitle { get; private init; }

    /// <summary>The actor's full name at the event; a later rename does not change it (R-3, G4).</summary>
    public string ActorName { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    /// <summary>When the recipient read it; <c>null</c> while unread.</summary>
    public DateTimeOffset? ReadAt { get; private set; }

    public bool IsRead => ReadAt is not null;

    /// <summary>Marks it read. One way only: a read notification keeps its first read time (R-8).</summary>
    public void MarkRead(DateTimeOffset now)
    {
        ReadAt ??= now;
    }
}
