using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Requests.Domain;

/// <summary>Who does something to a request: the signed-in user's id and name.</summary>
public sealed record Actor(Guid UserId, string FullName);

/// <summary>
/// A request to an IT unit (docs/domain.md: Talep). Its status changes only through its methods, never by
/// assignment (docs/conventions.md, Data rules); spec 0004 has only the creation transition.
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

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<RequestHistoryEntry> History => _history;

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
}
