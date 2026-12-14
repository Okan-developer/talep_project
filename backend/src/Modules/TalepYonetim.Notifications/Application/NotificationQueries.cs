using Microsoft.EntityFrameworkCore;
using TalepYonetim.Notifications.Domain;
using TalepYonetim.Notifications.Infrastructure;

namespace TalepYonetim.Notifications.Application;

/// <summary>
/// A notification as its recipient sees it (spec 0015, R-3): the event (<see cref="Kind"/>), Talep No, the title, the
/// actor's name and the time, and whether it is read. Nothing else of the request (AC-4).
/// </summary>
public sealed record NotificationView(
    Guid Id,
    NotificationKind Kind,
    string RequestNumber,
    string RequestTitle,
    string ActorName,
    DateTimeOffset OccurredAt,
    bool IsRead);

/// <summary>One page of the user's notifications, newest first; <see cref="TotalCount"/> counts all of them.</summary>
public sealed record NotificationPageView(NotificationView[] Items, int Page, int PageSize, int TotalCount);

/// <summary>The user's unread notifications (spec 0015, R-5).</summary>
public sealed record UnreadCountView(int Count);

/// <summary>
/// Spec 0015, R-4 / R-5 / R-7: every read is of the signed-in user's own notifications, and of nobody else's.
/// </summary>
public sealed class NotificationQueries(NotificationsDbContext db)
{
    public const int MaxPageSize = 20;

    public async Task<NotificationPageView> ListAsync(Guid recipientId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var own = db.Notifications.AsNoTracking().Where(n => n.RecipientId == recipientId);
        var total = await own.CountAsync(cancellationToken);
        var offset = (long)(page - 1) * pageSize; // long: an int overflows on a large page (review 0004 round 1 M-1)
        var items = offset >= total
            ? []
            : await own
                .OrderByDescending(n => n.OccurredAt)
                .ThenByDescending(n => n.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .Select(n => new NotificationView(n.Id, n.Kind, n.RequestNumber, n.RequestTitle, n.ActorName, n.OccurredAt, n.ReadAt != null))
                .ToArrayAsync(cancellationToken);
        return new NotificationPageView(items, page, pageSize, total);
    }

    public async Task<UnreadCountView> UnreadCountAsync(Guid recipientId, CancellationToken cancellationToken) =>
        new(await db.Notifications.CountAsync(n => n.RecipientId == recipientId && n.ReadAt == null, cancellationToken));
}
