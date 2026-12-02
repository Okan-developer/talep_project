namespace TalepYonetim.Requests.Domain;

/// <summary>Where a request is in its workflow (docs/domain.md: Talep Durumu). Not the approval status (BR-1).</summary>
public enum RequestStatus
{
    /// <summary>Onay Bekliyor.</summary>
    PendingApproval,

    /// <summary>Birime İletildi.</summary>
    ForwardedToUnit,

    /// <summary>Atandı.</summary>
    Assigned,

    /// <summary>İşlemde.</summary>
    InProgress,

    /// <summary>Ek Bilgi Bekleniyor.</summary>
    AwaitingInformation,

    /// <summary>Tamamlandı.</summary>
    Completed,

    /// <summary>Kapatıldı.</summary>
    Closed,

    /// <summary>Reddedildi.</summary>
    Rejected,

    /// <summary>İptal Edildi.</summary>
    Cancelled,
}
