using Microsoft.EntityFrameworkCore;
using TalepYonetim.Audit.Domain;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit.Application;

/// <summary>
/// Spec 0023, R-5 / BR-14: the assignee's release goes to the audit log in the releasing transaction — who did it, the
/// request, the previous and the new status. A rollback removes it too.
/// </summary>
internal sealed class RequestReleasedAuditHandler(AuditDbContext db, ModuleTransaction transaction) : IDomainEventSubscriber<RequestReleased>
{
    public async Task HandleAsync(RequestReleased domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var current = transaction.Require();
        db.Database.SetDbConnection(current.Connection, contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(current, cancellationToken);

        db.Entries.Add(new AuditEntry(
            Guid.CreateVersion7(domainEvent.OccurredAt),
            domainEvent.OccurredAt,
            domainEvent.ActorUserId,
            AuditEntry.RequestReleased,
            "Request",
            domainEvent.RequestId,
            $"{domainEvent.RequestNumber}: bırakıldı; durum {domainEvent.PreviousStatus} → {domainEvent.Status}"));
        await db.SaveChangesAsync(cancellationToken);
    }
}
