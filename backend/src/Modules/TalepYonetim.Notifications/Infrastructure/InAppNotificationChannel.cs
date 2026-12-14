using Microsoft.EntityFrameworkCore;
using TalepYonetim.Notifications.Contracts;
using TalepYonetim.Notifications.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Notifications.Infrastructure;

/// <summary>
/// Spec 0015, R-1 / R-9: stores each notification for its recipient, unread, in the transaction of the operation that
/// caused it. A rollback removes them too; a failed write fails the operation.
/// </summary>
internal sealed class InAppNotificationChannel(NotificationsDbContext db, ModuleTransaction transaction) : INotificationChannel
{
    public async Task DeliverAsync(IReadOnlyCollection<NotificationMessage> messages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (messages.Count == 0)
        {
            return;
        }

        var current = transaction.Require();
        db.Database.SetDbConnection(current.Connection, contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(current, cancellationToken);

        foreach (var message in messages)
        {
            db.Notifications.Add(new Notification(
                Guid.CreateVersion7(message.OccurredAt),
                message.RecipientId,
                message.Kind,
                message.RequestId,
                message.RequestNumber,
                message.RequestTitle,
                message.ActorName,
                message.OccurredAt));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
