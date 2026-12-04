using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Contracts;

/// <summary>
/// A system administrator changed a user's name, department or roles (spec 0005, R-8). Published inside
/// the changing transaction; the Audit module writes in that same transaction (BR-14).
/// </summary>
/// <param name="Changes">Only the changed fields with their before → after values, in Turkish; never a password, hash or token.</param>
public sealed record UserUpdated(Guid UserId, Guid ActorUserId, string Changes, DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>A system administrator deactivated or reactivated a user (spec 0005, R-5 / R-8).</summary>
public sealed record UserActivationChanged(Guid UserId, Guid ActorUserId, bool IsActive, string Changes, DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// A system administrator created a user (spec 0006, R-7). Published inside the creating transaction; the
/// Audit module writes in that same transaction (BR-14).
/// </summary>
/// <param name="Details">The new user's name, e-mail, department and roles, in Turkish; never the initial password, a hash or a token (R-8).</param>
public sealed record UserCreated(Guid UserId, Guid ActorUserId, string Details, DateTimeOffset OccurredAt) : IDomainEvent;
