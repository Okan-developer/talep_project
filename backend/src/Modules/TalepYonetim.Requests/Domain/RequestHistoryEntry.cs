namespace TalepYonetim.Requests.Domain;

/// <summary>What a history line records (docs/domain.md: Geçmiş).</summary>
public enum HistoryKind
{
    /// <summary>Talep oluşturuldu.</summary>
    Created,
}

/// <summary>One line of a request's history, shown to its users (BR-14). Append-only.</summary>
public sealed class RequestHistoryEntry
{
    internal RequestHistoryEntry(Guid id, Guid requestId, DateTimeOffset occurredAt, Guid actorUserId, string actorName, HistoryKind kind, RequestStatus status)
    {
        Id = id;
        RequestId = requestId;
        OccurredAt = occurredAt;
        ActorUserId = actorUserId;
        ActorName = actorName;
        Kind = kind;
        Status = status;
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
}
