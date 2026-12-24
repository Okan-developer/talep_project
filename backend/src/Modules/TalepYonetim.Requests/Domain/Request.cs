using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Requests.Domain;

/// <summary>
/// A request to an IT unit (docs/domain.md: Talep). Its status changes only through its methods, never by
/// assignment (docs/conventions.md, Data rules): creation (spec 0004), assignment (spec 0010) and the assignee's
/// work (spec 0011).
/// </summary>
public sealed class Request
{
    private readonly List<RequestHistoryEntry> _history = [];
    private readonly List<RequestComment> _comments = [];

#pragma warning disable CS8618 // EF Core materialises through this constructor
    private Request()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public string Number { get; private set; }

    public string Title { get; private set; }

    public string Description { get; private set; }

    public ItUnit ItUnit { get; private set; }

    public Guid CategoryId { get; private set; }

    public Priority Priority { get; private set; }

    public Guid RequesterId { get; private set; }

    public Guid RequesterDepartmentId { get; private set; }

    public RequestStatus Status { get; private set; }

    /// <summary>The IT staff member the request is assigned to (spec 0010, R-4); <c>null</c> until it is.</summary>
    public Guid? AssigneeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// The row version (PostgreSQL <c>xmin</c>): it changes on every write, so a change made by someone else since
    /// the request was read is caught (docs/conventions.md, Data rules; spec 0010, R-7).
    /// </summary>
    public uint Version { get; private set; }

    public IReadOnlyList<RequestHistoryEntry> History => _history;

    /// <summary>Its comments, internal notes and resolution notes (spec 0012), in the order written.</summary>
    public IReadOnlyList<RequestComment> Comments => _comments;

    /// <summary>Whether comments can still be written: not "Kapatıldı", "Reddedildi" or "İptal Edildi" (spec 0012, R-5).</summary>
    public bool AcceptsComments => Status is not (RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Cancelled);

    /// <summary>
    /// Whether <paramref name="actor"/> reads and writes internal notes: an IT role, by role, whoever's request it is
    /// (spec 0012, R-4 / Q3). Whether they see the request at all is the visibility filter's question (BR-17).
    /// </summary>
    public static bool SeesInternalNotes(Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return actor.HoldsItRole;
    }

    /// <summary>Whether the status lets the request be assigned or reassigned (spec 0010, R-4 / R-5; BR-2).</summary>
    public bool AcceptsAssignment => Status is RequestStatus.ForwardedToUnit or RequestStatus.Assigned or RequestStatus.InProgress;

    /// <summary>Whether the request can be claimed: "Birime İletildi" and unassigned (spec 0020, R-1 / S1).</summary>
    public bool AcceptsClaim => Status == RequestStatus.ForwardedToUnit && AssigneeId is null;

    /// <summary>
    /// Spec 0020, R-1 / R-2 / R-5 (BR-11): a staff member of the request's unit assigns it to themselves.
    /// </summary>
    /// <returns><c>null</c> when claimed, otherwise why not; a refused call changes nothing.</returns>
    public ClaimRefusal? Claim(Assignee self, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(actor);
        if (!actor.IsStaffOf(ItUnit) || self.UserId != actor.UserId)
        {
            throw new InvalidOperationException("Only staff of the request's unit claim it, for themselves.");
        }

        if (!AcceptsClaim)
        {
            return ClaimRefusal.NotClaimable;
        }

        AssigneeId = self.UserId;
        Status = RequestStatus.Assigned;
        _history.Add(new RequestHistoryEntry(
            Guid.CreateVersion7(now),
            Id,
            now,
            actor.UserId,
            actor.FullName,
            HistoryKind.Assigned,
            Status,
            self.FullName,
            null));
        return null;
    }

    /// <summary>Whether the assignee may give the request back to its unit: "Atandı" only (spec 0023, R-1 / S2).</summary>
    public bool AcceptsRelease => Status == RequestStatus.Assigned && AssigneeId is not null;

    /// <summary>
    /// Spec 0023, R-1…R-3 / R-5: the assignee, still staff of the request's unit, gives an "Atandı" request back to its
    /// unit: "Birime İletildi", unassigned, with a "Bırakıldı" history line.
    /// </summary>
    /// <returns><c>null</c> when released, otherwise why not; a refused call changes nothing.</returns>
    public ReleaseRefusal? Release(Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!IsWorkedOnBy(actor))
        {
            throw new InvalidOperationException("Only the request's assignee, staff of its unit, releases it.");
        }

        if (!AcceptsRelease)
        {
            return ReleaseRefusal.NotReleasable;
        }

        AssigneeId = null;
        Status = RequestStatus.ForwardedToUnit;
        _history.Add(new RequestHistoryEntry(Guid.CreateVersion7(now), Id, now, actor.UserId, actor.FullName, HistoryKind.Released, Status));
        return null;
    }

    /// <summary>
    /// Whether <paramref name="actor"/> works on the request (spec 0011, R-4; BR-12): it is assigned to them and they
    /// are still staff of its unit — the same rule that lets the assignee see it (plan 0010, Risk 4).
    /// </summary>
    public bool IsWorkedOnBy(Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return AssigneeId == actor.UserId && actor.StaffUnits.Contains(ItUnit);
    }

    /// <summary>The status the assignee's next step leads to (spec 0011, R-2 / R-3), or <c>null</c> when there is none.</summary>
    public RequestStatus? NextWorkStatus => Status switch
    {
        RequestStatus.Assigned => RequestStatus.InProgress,
        RequestStatus.InProgress => RequestStatus.Completed,
        _ => null,
    };

    /// <summary>
    /// Creates a request in the category's unit. A workflow without steps sends it straight to the unit
    /// (BR-5; docs/domain.md transition "(yeni) → Birime İletildi"). Workflows with steps (BR-3) are not
    /// part of spec 0004 and are refused.
    /// </summary>
    public static Request Create(
        RequestNumber number,
        CategoryInfo category,
        Priority priority,
        string title,
        string description,
        Actor requester,
        Guid requesterDepartmentId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(requester);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (category.ApprovalStepCount != 0)
        {
            throw new NotSupportedException("Categories with approval steps arrive with the approval workflow spec.");
        }

        var request = new Request
        {
            Id = Guid.CreateVersion7(now),
            Number = number.ToString(),
            Title = title.Trim(),
            Description = description.Trim(),
            ItUnit = category.ItUnit,
            CategoryId = category.Id,
            Priority = priority,
            RequesterId = requester.UserId,
            RequesterDepartmentId = requesterDepartmentId,
            Status = RequestStatus.ForwardedToUnit,
            CreatedAt = now,
        };
        request._history.Add(new RequestHistoryEntry(
            Guid.CreateVersion7(now), request.Id, now, requester.UserId, requester.FullName, HistoryKind.Created, request.Status));
        return request;
    }

    /// <summary>
    /// Spec 0010, R-4 / R-5 (BR-2, BR-11): gives the request to <paramref name="assignee"/>. "Birime İletildi" →
    /// "Atandı"; "Atandı" or "İşlemde" → "Atandı" with another person. Who may assign (the unit's manager) and
    /// whom (the unit's active staff) the caller has checked; the status and the person are checked here.
    /// </summary>
    /// <param name="previousAssigneeName">The current assignee's name as it is now, for the history line.</param>
    /// <returns><c>null</c> when assigned, otherwise why not; a refused call changes nothing.</returns>
    public AssignmentRefusal? Assign(Assignee assignee, string? previousAssigneeName, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assignee);
        ArgumentNullException.ThrowIfNull(actor);
        if (!actor.Manages(ItUnit))
        {
            throw new InvalidOperationException("Only the request's unit manager assigns it.");
        }

        if (!AcceptsAssignment)
        {
            return AssignmentRefusal.StatusNotAssignable;
        }

        if (AssigneeId == assignee.UserId)
        {
            return AssignmentRefusal.SameAssignee;
        }

        var kind = AssigneeId is not null ? HistoryKind.Reassigned : HistoryKind.Assigned;
        AssigneeId = assignee.UserId;
        Status = RequestStatus.Assigned;
        _history.Add(new RequestHistoryEntry(
            Guid.CreateVersion7(now),
            Id,
            now,
            actor.UserId,
            actor.FullName,
            kind,
            Status,
            assignee.FullName,
            kind == HistoryKind.Reassigned ? previousAssigneeName ?? string.Empty : null));
        return null;
    }

    /// <summary>
    /// Spec 0011, R-2…R-4 (BR-2, BR-12): the assignee moves the request one step on: "Atandı" → "İşlemde", or
    /// "İşlemde" → "Tamamlandı". Only those two moves exist; any other <paramref name="target"/> is refused.
    /// </summary>
    /// <param name="resolutionNote">
    /// Spec 0012, R-7: an optional note written with the completion, as a "Çözüm notu" comment; blank means none (G3).
    /// The caller has checked its text (<see cref="CommentText"/>) and that the target is "Tamamlandı".
    /// </param>
    /// <returns><c>null</c> when moved, otherwise why not; a refused call changes nothing.</returns>
    public WorkStatusRefusal? ChangeWorkStatus(RequestStatus target, Actor actor, DateTimeOffset now, string? resolutionNote = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!IsWorkedOnBy(actor))
        {
            throw new InvalidOperationException("Only the request's assignee, staff of its unit, moves its work on.");
        }

        if (NextWorkStatus != target)
        {
            return WorkStatusRefusal.TransitionNotAllowed;
        }

        var hasNote = !CommentText.IsBlank(resolutionNote);
        if (hasNote && (target != RequestStatus.Completed || CommentText.Check(resolutionNote) is not null))
        {
            throw new InvalidOperationException("A resolution note is written only on completion, and within the comment rules.");
        }

        Status = target;
        var kind = target == RequestStatus.InProgress ? HistoryKind.Started : HistoryKind.Completed;
        _history.Add(new RequestHistoryEntry(Guid.CreateVersion7(now), Id, now, actor.UserId, actor.FullName, kind, Status));
        if (hasNote)
        {
            // "Tamamlandı", then "Yorum eklendi": every comment has its line (R-8; plan 0012, Risk 4). History is read
            // by time, then id, and two version-7 ids of one millisecond have no order: a microsecond later (the
            // database's precision) keeps the two lines in this order; the minute shown does not change.
            Write(CommentKind.ResolutionNote, resolutionNote!, actor, now.AddMicroseconds(1));
        }

        return null;
    }

    /// <summary>
    /// Spec 0012, R-1…R-5 / R-8: adds a comment, or an internal note, with its history line. Who may see the request
    /// the caller has checked (the visibility filter); the status and the internal-note right are checked here.
    /// The request's own row does not change, so its version stays (G1).
    /// </summary>
    /// <returns><c>null</c> when written, otherwise why not; a refused call changes nothing.</returns>
    public CommentRefusal? AddComment(string body, bool isInternal, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (CommentText.Check(body) is not null)
        {
            throw new ArgumentException("The caller checks the comment's text first.", nameof(body));
        }

        if (isInternal && !SeesInternalNotes(actor))
        {
            return CommentRefusal.InternalNoteNotAllowed;
        }

        if (!AcceptsComments)
        {
            return CommentRefusal.StatusClosed;
        }

        Write(isInternal ? CommentKind.InternalNote : CommentKind.Comment, body, actor, now);
        return null;
    }

    private void Write(CommentKind kind, string body, Actor actor, DateTimeOffset now)
    {
        _comments.Add(new RequestComment(Guid.CreateVersion7(now), Id, now, actor.UserId, actor.FullName, kind, body.Trim()));
        _history.Add(new RequestHistoryEntry(
            Guid.CreateVersion7(now),
            Id,
            now,
            actor.UserId,
            actor.FullName,
            kind == CommentKind.InternalNote ? HistoryKind.InternalNoteAdded : HistoryKind.CommentAdded,
            Status));
    }
}
