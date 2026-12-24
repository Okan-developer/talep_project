namespace TalepYonetim.Notifications.Domain;

/// <summary>
/// What a notification tells its recipient (spec 0015, R-2). The screen writes the Turkish text of each kind; the
/// texts are given here as the spec has them.
/// </summary>
public enum NotificationKind
{
    /// <summary>"Biriminize yeni talep geldi": to the unit's managers, for a request forwarded straight to the unit.</summary>
    NewRequestInUnit,

    /// <summary>"Size talep atandı": to the assignee.</summary>
    AssignedToYou,

    /// <summary>"Talebiniz atandı": to the requester.</summary>
    YourRequestAssigned,

    /// <summary>"Talep başka personele atandı": to the previous assignee of a reassigned request.</summary>
    ReassignedAway,

    /// <summary>"Talebiniz işleme alındı": to the requester.</summary>
    YourRequestInProgress,

    /// <summary>"Talebiniz tamamlandı": to the requester.</summary>
    YourRequestCompleted,

    /// <summary>"Biriminizdeki talep üstlenildi": to the unit's managers, when its staff claim a request (spec 0021).</summary>
    UnitRequestClaimed,

    /// <summary>"Biriminizdeki talep bırakıldı": to the unit's managers, when its assignee gives a request back (spec 0023).</summary>
    UnitRequestReleased,
}
