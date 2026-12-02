using Microsoft.EntityFrameworkCore;
using TalepYonetim.Audit.Domain;
using TalepYonetim.Audit.Infrastructure;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Audit.Application;

/// <summary>
/// Spec 0007, R-6 / BR-14: a password change goes to the audit log in the changing transaction — who,
/// what and when; never the password, its hash or a token.
/// </summary>
internal sealed class PasswordChangedAuditHandler(AuditDbContext db, ModuleTransaction transaction) : IDomainEventSubscriber<PasswordChanged>
{
    public async Task HandleAsync(PasswordChanged domainEvent, CancellationToken cancellationToken)
    {
        var current = transaction.Require();
        db.Database.SetDbConnection(current.Connection, contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(current, cancellationToken);

        db.Entries.Add(new AuditEntry(
            Guid.CreateVersion7(domainEvent.OccurredAt),
            domainEvent.OccurredAt,
            domainEvent.UserId,
            AuditEntry.PasswordChanged,
            "User",
            domainEvent.UserId,
            "Parola değiştirildi"));
        await db.SaveChangesAsync(cancellationToken);
    }
}
