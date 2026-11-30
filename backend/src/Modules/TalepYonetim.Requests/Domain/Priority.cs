namespace TalepYonetim.Requests.Domain;

/// <summary>Request priority (docs/domain.md: Öncelik). The form's default is <see cref="Medium"/> (spec 0004, R-3).</summary>
public enum Priority
{
    /// <summary>Düşük.</summary>
    Low,

    /// <summary>Orta.</summary>
    Medium,

    /// <summary>Yüksek.</summary>
    High,

    /// <summary>Kritik.</summary>
    Critical,
}
