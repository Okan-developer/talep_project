using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Contracts;

/// <summary>
/// A request was created (spec 0004, R-6). Published inside the creating transaction; handlers in
/// other modules (Audit) write in that same transaction (BR-14).
/// </summary>
/// <param name="Status">The status the request got on creation, as its contract name (e.g. <c>forwardedToUnit</c>).</param>
public sealed record RequestCreated(
    Guid RequestId,
    string RequestNumber,
    Guid ActorUserId,
    string Status,
    DateTimeOffset OccurredAt) : IDomainEvent;
