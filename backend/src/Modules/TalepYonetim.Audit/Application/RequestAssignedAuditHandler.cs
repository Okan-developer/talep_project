using Microsoft.EntityFrameworkCore;
using TalepYonetim.Audit.Domain;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit.Application;

/// <summary>
/// Spec 0010, R-6 / BR-14: an assignment goes to the audit log in the assigning transaction — who did it, the
/// request, the previous and the new assignee, the previous and the new status. A rollback removes it too.
/// </summary>
internal sealed class RequestAssignedAuditHandler(AuditDbContext db, ModuleTransaction transaction) : IDomainEventSubscriber<RequestAssigned>
{
    public async Task HandleAsync(RequestAssigned domainEvent, CancellationToken cancellationToken)
    {
        var current = transaction.Require();
        db.Database.SetDbConnection(current.Connection, contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(current, cancellationToken);

        var previous = domainEvent.PreviousAssigneeId is { } previousId
            ? $"{domainEvent.PreviousAssigneeName} ({previousId})"
            : "—";
        db.Entries.Add(new AuditEntry(
            Guid.CreateVersion7(domainEvent.OccurredAt),
            domainEvent.OccurredAt,
            domainEvent.ActorUserId,
            AuditEntry.RequestAssigned,
            "Request",
            domainEvent.RequestId,
            $"{domainEvent.RequestNumber}: atanan {previous} → {domainEvent.AssigneeName} ({domainEvent.AssigneeId}); "
            + $"durum {domainEvent.PreviousStatus} → {domainEvent.Status}"));
        await db.SaveChangesAsync(cancellationToken);
    }
}
