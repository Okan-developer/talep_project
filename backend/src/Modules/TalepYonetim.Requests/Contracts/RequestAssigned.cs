using TalepYonetim.Catalog.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Contracts;

/// <summary>
/// A request was assigned or reassigned (spec 0010, R-6). Published inside the assigning transaction; handlers in
/// other modules (Audit) write in that same transaction (BR-14).
/// </summary>
/// <param name="PreviousAssigneeId">The assignee before; <c>null</c> on a first assignment.</param>
/// <param name="PreviousStatus">The status before, as its contract name (e.g. <c>forwardedToUnit</c>).</param>
/// <param name="Status">The status after, as its contract name (always <c>assigned</c>).</param>
/// <param name="Title">The request's title, for notifications (spec 0015).</param>
/// <param name="RequesterId">Who opened the request, for notifications (spec 0015).</param>
/// <param name="ItUnit">The request's unit: whether the previous assignee could see it (spec 0015, R-4; review r1 M-1).</param>
/// <param name="ByClaim">Whether the assignee claimed the request themselves (spec 0020): the unit's managers are told
/// (spec 0021, R-1). Said, never inferred: a manager who is staff may assign the request to themselves (G3).</param>
public sealed record RequestAssigned(
    Guid RequestId,
    string RequestNumber,
    Guid ActorUserId,
    Guid? PreviousAssigneeId,
    string? PreviousAssigneeName,
    Guid AssigneeId,
    string AssigneeName,
    string PreviousStatus,
    string Status,
    DateTimeOffset OccurredAt,
    string Title,
    Guid RequesterId,
    ItUnit ItUnit,
    bool ByClaim) : IDomainEvent;
