using Microsoft.EntityFrameworkCore;
using TalepYonetim.Audit.Domain;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit.Application;

/// <summary>
/// Spec 0011, R-5 / BR-14: the assignee's status change goes to the audit log in the changing transaction — who
/// did it, the request, the previous and the new status. A rollback removes it too.
/// </summary>
internal sealed class RequestStatusChangedAuditHandler(AuditDbContext db, ModuleTransaction transaction) : IDomainEventSubscriber<RequestStatusChanged>
{
    public async Task HandleAsync(RequestStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        var current = transaction.Require();
        db.Database.SetDbConnection(current.Connection, contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(current, cancellationToken);

        db.Entries.Add(new AuditEntry(
            Guid.CreateVersion7(domainEvent.OccurredAt),
            domainEvent.OccurredAt,
            domainEvent.ActorUserId,
            AuditEntry.RequestStatusChanged,
            "Request",
            domainEvent.RequestId,
            $"{domainEvent.RequestNumber}: durum {domainEvent.PreviousStatus} → {domainEvent.Status}"));
        await db.SaveChangesAsync(cancellationToken);
    }
}
