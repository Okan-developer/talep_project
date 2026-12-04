using Microsoft.EntityFrameworkCore;
using TalepYonetim.Audit.Domain;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit.Application;

/// <summary>
/// Spec 0005, R-8 / spec 0006, R-7 / BR-14: every user creation, edit, deactivation and reactivation goes to the audit log in the
/// changing transaction. The audit context joins that transaction's connection, so a rollback removes
/// the entry too, and a failing write here rolls the change back.
/// </summary>
internal sealed class UserAuditHandlers(AuditDbContext db, ModuleTransaction transaction)
    : IDomainEventSubscriber<UserCreated>, IDomainEventSubscriber<UserUpdated>, IDomainEventSubscriber<UserActivationChanged>
{
    public const string SubjectType = "User";

    public Task HandleAsync(UserCreated domainEvent, CancellationToken cancellationToken) =>
        WriteAsync(domainEvent.OccurredAt, domainEvent.ActorUserId, AuditEntry.UserCreated, domainEvent.UserId, domainEvent.Details, cancellationToken);

    public Task HandleAsync(UserUpdated domainEvent, CancellationToken cancellationToken) =>
        WriteAsync(domainEvent.OccurredAt, domainEvent.ActorUserId, AuditEntry.UserUpdated, domainEvent.UserId, domainEvent.Changes, cancellationToken);

    public Task HandleAsync(UserActivationChanged domainEvent, CancellationToken cancellationToken) =>
        WriteAsync(
            domainEvent.OccurredAt,
            domainEvent.ActorUserId,
            domainEvent.IsActive ? AuditEntry.UserActivated : AuditEntry.UserDeactivated,
            domainEvent.UserId,
            domainEvent.Changes,
            cancellationToken);

    private async Task WriteAsync(
        DateTimeOffset occurredAt, Guid actor, string action, Guid subject, string details, CancellationToken cancellationToken)
    {
        var current = transaction.Require();
        db.Database.SetDbConnection(current.Connection, contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(current, cancellationToken);

        db.Entries.Add(new AuditEntry(Guid.CreateVersion7(occurredAt), occurredAt, actor, action, SubjectType, subject, details));
        await db.SaveChangesAsync(cancellationToken);
    }
}
