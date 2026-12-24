using TalepYonetim.Catalog.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Contracts;

/// <summary>
/// The assignee gave a request back to its unit: "Atandı" → "Birime İletildi", unassigned (spec 0023, R-2). Published
/// inside the releasing transaction; handlers in other modules (Audit, Notifications) write in that same transaction
/// (BR-14).
/// </summary>
/// <param name="ActorUserId">The releaser: the assignee until now.</param>
/// <param name="PreviousStatus">The status before, as its contract name (always <c>assigned</c>).</param>
/// <param name="Status">The status after, as its contract name (always <c>forwardedToUnit</c>).</param>
/// <param name="Title">The request's title, for notifications (spec 0015).</param>
/// <param name="RequesterId">Who opened the request.</param>
/// <param name="ItUnit">The request's unit: its managers are told (spec 0023, R-6).</param>
public sealed record RequestReleased(
    Guid RequestId,
    string RequestNumber,
    Guid ActorUserId,
    string PreviousStatus,
    string Status,
    DateTimeOffset OccurredAt,
    string Title,
    Guid RequesterId,
    ItUnit ItUnit) : IDomainEvent;
