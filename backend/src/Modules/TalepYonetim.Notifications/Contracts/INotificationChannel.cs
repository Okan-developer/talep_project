using TalepYonetim.Notifications.Domain;

namespace TalepYonetim.Notifications.Contracts;

/// <summary>A notification to deliver: who gets it, what it says and which request it is about (spec 0015, R-3).</summary>
public sealed record NotificationMessage(
    Guid RecipientId,
    NotificationKind Kind,
    Guid RequestId,
    string RequestNumber,
    string RequestTitle,
    string ActorName,
    DateTimeOffset OccurredAt);

/// <summary>
/// A way to deliver notifications (docs/architecture.md, Notifications). Today the in-app channel is the only one; a
/// new channel (e-mail) is a new implementation, the event handlers stay as they are. A channel runs inside the
/// transaction of the operation that caused the event: if it fails, the operation fails (spec 0015, R-9).
/// </summary>
public interface INotificationChannel
{
    Task DeliverAsync(IReadOnlyCollection<NotificationMessage> messages, CancellationToken cancellationToken);
}
