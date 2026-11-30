using Microsoft.EntityFrameworkCore;
using TalepYonetim.Audit.Domain;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit.Application;

/// <summary>
/// Spec 0004, R-6 / BR-14: a request's first status goes to the audit log in the creating transaction.
/// The audit context joins that transaction's connection, so a rollback removes the entry too.
/// </summary>
internal sealed class RequestCreatedAuditHandler(AuditDbContext db, ModuleTransaction transaction) : IDomainEventSubscriber<RequestCreated>
{
    public async Task HandleAsync(RequestCreated domainEvent, CancellationToken cancellationToken)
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
            $"{domainEvent.RequestNumber}: (yeni) → {domainEvent.Status}"));
        await db.SaveChangesAsync(cancellationToken);
    }
}
