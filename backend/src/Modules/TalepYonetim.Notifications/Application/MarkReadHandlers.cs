using Microsoft.EntityFrameworkCore;
using TalepYonetim.Notifications.Infrastructure;

namespace TalepYonetim.Notifications.Application;

/// <summary>
/// Spec 0015, R-4 / R-8: the user marks their own notifications read, one or all. Another user's notification is
/// not found, exactly as a missing one, and stays unread.
/// </summary>
public sealed class MarkReadHandlers(NotificationsDbContext db, TimeProvider timeProvider)
{
    /// <summary><c>false</c> when the user has no such notification; marking a read one again changes nothing.</summary>
    public async Task<bool> MarkAsync(Guid recipientId, Guid notificationId, CancellationToken cancellationToken)
    {
        var notification = await db.Notifications
            .SingleOrDefaultAsync(n => n.Id == notificationId && n.RecipientId == recipientId, cancellationToken);
        if (notification is null)
        {
            return false;
        }

        notification.MarkRead(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task MarkAllAsync(Guid recipientId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await db.Notifications
            .Where(n => n.RecipientId == recipientId && n.ReadAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAt, now), cancellationToken);
    }
}
