using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Contracts;

/// <summary>
/// A user changed their own password (spec 0007, R-6). Published inside the changing transaction;
/// handlers in other modules (Audit) join that transaction. Carries no password, hash or token.
/// </summary>
public sealed record PasswordChanged(Guid UserId, DateTimeOffset OccurredAt) : IDomainEvent;
