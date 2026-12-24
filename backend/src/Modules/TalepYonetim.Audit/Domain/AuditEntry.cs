namespace TalepYonetim.Audit.Domain;

/// <summary>
/// One immutable record of a critical operation (docs/domain.md: Denetim Kaydı; BR-14). Append-only:
/// the type has no way to change or remove an entry once it exists.
/// </summary>
public sealed class AuditEntry
{
    /// <summary>A request's status was set: its first status on creation (spec 0004), the assignee's steps (spec 0011).</summary>
    public const string RequestStatusChanged = "RequestStatusChanged";

    /// <summary>A request was assigned or reassigned (spec 0010, R-6).</summary>
    public const string RequestAssigned = "RequestAssigned";

    /// <summary>The assignee gave a request back to its unit (spec 0023, R-5).</summary>
    public const string RequestReleased = "RequestReleased";

    /// <summary>A system administrator created a user (spec 0006, R-7).</summary>
    public const string UserCreated = "UserCreated";

    /// <summary>A user's name, department or roles changed (spec 0005, R-8).</summary>
    public const string UserUpdated = "UserUpdated";

    /// <summary>A user was deactivated (spec 0005, R-8).</summary>
    public const string UserDeactivated = "UserDeactivated";

    /// <summary>A user was reactivated (spec 0005, R-8).</summary>
    public const string UserActivated = "UserActivated";

    /// <summary>A user changed their own password (spec 0007, R-6).</summary>
    public const string PasswordChanged = "PasswordChanged";

    public AuditEntry(Guid id, DateTimeOffset occurredAt, Guid actorUserId, string action, string subjectType, Guid subjectId, string details)
    {
        Id = id;
        OccurredAt = occurredAt;
        ActorUserId = actorUserId;
        Action = action;
        SubjectType = subjectType;
        SubjectId = subjectId;
        Details = details;
    }

    public Guid Id { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    public Guid ActorUserId { get; private init; }

    /// <summary>What happened, e.g. <see cref="RequestStatusChanged"/>.</summary>
    public string Action { get; private init; }

    /// <summary>The kind of record it happened to, e.g. <c>Request</c>.</summary>
    public string SubjectType { get; private init; }

    public Guid SubjectId { get; private init; }

    /// <summary>A short human-readable account, e.g. <c>TLP-2026-000001: (yeni) → forwardedToUnit</c>.</summary>
    public string Details { get; private init; }
}
