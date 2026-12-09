using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Requests.Domain;

/// <summary>
/// A request to an IT unit (docs/domain.md: Talep). Its status changes only through its methods, never by
/// assignment (docs/conventions.md, Data rules): creation (spec 0004) and assignment (spec 0010).
/// </summary>
public sealed class Request
{
    private readonly List<RequestHistoryEntry> _history = [];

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

    /// <summary>Whether the status lets the request be assigned or reassigned (spec 0010, R-4 / R-5; BR-2).</summary>
    public bool AcceptsAssignment => Status is RequestStatus.ForwardedToUnit or RequestStatus.Assigned or RequestStatus.InProgress;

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
}
