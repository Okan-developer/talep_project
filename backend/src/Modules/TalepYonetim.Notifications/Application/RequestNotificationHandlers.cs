using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Notifications.Contracts;
using TalepYonetim.Notifications.Domain;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Notifications.Application;

/// <summary>
/// Spec 0015, R-1 / R-2 / R-9: turns the request events into notifications, inside the transaction that published
/// them. The rule picks the recipients (<see cref="NotificationRecipients"/>); inactive users are left out here; the
/// actor's name is read now, at the event (R-3, G4). A request forwarded to its unit also tells the unit's active staff
/// (spec 0019, R-1): the same staff the visibility rule lets see it (spec 0018, R-1). A claim also tells the unit's
/// active managers (spec 0021, R-1). A release tells the unit's active managers (spec 0023, R-6).
/// </summary>
internal sealed class RequestNotificationHandlers(IItUnitDirectory units, INotificationChannel channel)
    : IDomainEventSubscriber<RequestCreated>, IDomainEventSubscriber<RequestAssigned>, IDomainEventSubscriber<RequestStatusChanged>,
      IDomainEventSubscriber<RequestReleased>
{
    public async Task HandleAsync(RequestCreated domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        if (!string.Equals(domainEvent.Status, NotificationRecipients.ForwardedToUnit, StringComparison.Ordinal))
        {
            return; // awaiting approval: nobody yet (R-2)
        }

        var managers = await units.ListManagersAsync(domainEvent.ItUnit, cancellationToken);
        var staff = await units.ListStaffAsync(domainEvent.ItUnit, cancellationToken);
        await DeliverAsync(
            NotificationRecipients.ForCreated(domainEvent.Status, managers, staff.Select(s => s.UserId), domainEvent.ActorUserId),
            domainEvent.RequestId,
            domainEvent.RequestNumber,
            domainEvent.Title,
            domainEvent.ActorUserId,
            domainEvent.OccurredAt,
            cancellationToken);
    }

    public async Task HandleAsync(RequestAssigned domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        if (domainEvent.ByClaim)
        {
            // Spec 0021, R-1: a claim also tells the unit's managers; a claim has no previous assignee (spec 0020, S1)
            var managers = await units.ListManagersAsync(domainEvent.ItUnit, cancellationToken);
            await DeliverAsync(
                NotificationRecipients.ForClaimed(domainEvent.AssigneeId, domainEvent.RequesterId, managers, domainEvent.ActorUserId),
                domainEvent.RequestId,
                domainEvent.RequestNumber,
                domainEvent.Title,
                domainEvent.ActorUserId,
                domainEvent.OccurredAt,
                cancellationToken);
            return;
        }

        // R-4: the previous assignee is told only if they could see the request just before the reassignment — still
        // staff (or manager) of its unit. One who left the unit saw it no more (review r1 M-1).
        Guid? previous = domainEvent.PreviousAssigneeId is { } previousId
            && await CouldSeeAsync(previousId, domainEvent.ItUnit, cancellationToken)
            ? previousId
            : null;
        await DeliverAsync(
            NotificationRecipients.ForAssigned(domainEvent.AssigneeId, domainEvent.RequesterId, previous, domainEvent.ActorUserId),
            domainEvent.RequestId,
            domainEvent.RequestNumber,
            domainEvent.Title,
            domainEvent.ActorUserId,
            domainEvent.OccurredAt,
            cancellationToken);
    }

    public Task HandleAsync(RequestStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return DeliverAsync(
            NotificationRecipients.ForStatusChanged(domainEvent.Status, domainEvent.RequesterId, domainEvent.ActorUserId),
            domainEvent.RequestId,
            domainEvent.RequestNumber,
            domainEvent.Title,
            domainEvent.ActorUserId,
            domainEvent.OccurredAt,
            cancellationToken);
    }

    public async Task HandleAsync(RequestReleased domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var managers = await units.ListManagersAsync(domainEvent.ItUnit, cancellationToken);
        await DeliverAsync(
            NotificationRecipients.ForReleased(managers, domainEvent.ActorUserId),
            domainEvent.RequestId,
            domainEvent.RequestNumber,
            domainEvent.Title,
            domainEvent.ActorUserId,
            domainEvent.OccurredAt,
            cancellationToken);
    }

    /// <summary>The unit side of the request visibility rule (BR-17): its staff and its manager; nobody inactive.</summary>
    private async Task<bool> CouldSeeAsync(Guid userId, ItUnit unit, CancellationToken cancellationToken)
    {
        var standing = await units.StandingOfAsync(userId, cancellationToken);
        return standing.ManagedUnit == unit || standing.StaffUnits.Contains(unit);
    }

    private async Task DeliverAsync(
        IReadOnlyList<Recipient> recipients,
        Guid requestId,
        string requestNumber,
        string title,
        Guid actorId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        if (recipients.Count == 0)
        {
            return;
        }

        var active = (await units.ActiveAmongAsync(recipients.Select(r => r.UserId).ToList(), cancellationToken)).ToHashSet();
        var messages = recipients.Where(r => active.Contains(r.UserId)).ToList();
        if (messages.Count == 0)
        {
            return;
        }

        var actorName = (await units.NamesOfAsync([actorId], cancellationToken)).GetValueOrDefault(actorId, string.Empty);
        await channel.DeliverAsync(
            messages.Select(r => new NotificationMessage(r.UserId, r.Kind, requestId, requestNumber, title, actorName, occurredAt)).ToList(),
            cancellationToken);
    }
}
