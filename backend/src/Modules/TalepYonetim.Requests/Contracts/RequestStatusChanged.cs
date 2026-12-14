using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Contracts;

/// <summary>
/// The assignee moved a request on: "Atandı" → "İşlemde" or "İşlemde" → "Tamamlandı" (spec 0011, R-5). Published inside
/// the changing transaction; handlers in other modules (Audit) write in that same transaction (BR-14).
/// </summary>
/// <param name="PreviousStatus">The status before, as its contract name (e.g. <c>assigned</c>).</param>
/// <param name="Status">The status after, as its contract name (e.g. <c>inProgress</c>).</param>
/// <param name="Title">The request's title, for notifications (spec 0015).</param>
/// <param name="RequesterId">Who opened the request, for notifications (spec 0015).</param>
public sealed record RequestStatusChanged(
    Guid RequestId,
    string RequestNumber,
    Guid ActorUserId,
    string PreviousStatus,
    string Status,
    DateTimeOffset OccurredAt,
    string Title,
    Guid RequesterId) : IDomainEvent;
