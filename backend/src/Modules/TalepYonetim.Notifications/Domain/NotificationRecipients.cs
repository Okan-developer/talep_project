namespace TalepYonetim.Notifications.Domain;

/// <summary>A recipient and the kind of notification they get.</summary>
public sealed record Recipient(Guid UserId, NotificationKind Kind);

/// <summary>
/// Spec 0015, R-2: who is notified of a request event, and with what. Pure: the candidates come in the order of the
/// spec's table; the actor is left out, and a person who matches more than one row keeps the first (G1). Every
/// candidate must see the request just before or just after the event (R-4): the unit's managers, the requester and
/// the new assignee (staff of the unit, checked by the assignment) do; the previous assignee is passed in only when
/// they still could just before (the caller checks, review r1 M-1). Whether a candidate is active is the caller's
/// to check too.
/// </summary>
public static class NotificationRecipients
{
    /// <summary>The status names as the request events carry them (camelCase contract names).</summary>
    public const string ForwardedToUnit = "forwardedToUnit";
    public const string InProgress = "inProgress";
    public const string Completed = "completed";

    /// <summary>A created request: its unit's managers, only when it went straight to the unit (0-step flow).</summary>
    public static IReadOnlyList<Recipient> ForCreated(string status, IEnumerable<Guid> unitManagers, Guid actorId) =>
        string.Equals(status, ForwardedToUnit, StringComparison.Ordinal)
            ? Pick(unitManagers.Select(id => new Recipient(id, NotificationKind.NewRequestInUnit)), actorId)
            : [];

    /// <summary>An assignment or reassignment: the new assignee, the requester, then the previous assignee.</summary>
    public static IReadOnlyList<Recipient> ForAssigned(Guid assigneeId, Guid requesterId, Guid? previousAssigneeId, Guid actorId)
    {
        var candidates = new List<Recipient>(3)
        {
            new(assigneeId, NotificationKind.AssignedToYou),
            new(requesterId, NotificationKind.YourRequestAssigned),
        };
        if (previousAssigneeId is { } previous)
        {
            candidates.Add(new Recipient(previous, NotificationKind.ReassignedAway));
        }

        return Pick(candidates, actorId);
    }

    /// <summary>A step of the work: the requester, on "İşlemde" and on "Tamamlandı" only.</summary>
    public static IReadOnlyList<Recipient> ForStatusChanged(string status, Guid requesterId, Guid actorId)
    {
        NotificationKind? kind = status switch
        {
            InProgress => NotificationKind.YourRequestInProgress,
            Completed => NotificationKind.YourRequestCompleted,
            _ => null,
        };
        return kind is { } known ? Pick([new Recipient(requesterId, known)], actorId) : [];
    }

    private static List<Recipient> Pick(IEnumerable<Recipient> candidates, Guid actorId)
    {
        var seen = new HashSet<Guid> { actorId };
        return candidates.Where(c => seen.Add(c.UserId)).ToList();
    }
}
