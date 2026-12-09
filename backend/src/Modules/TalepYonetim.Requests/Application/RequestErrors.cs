using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>Turkish business errors of request assignment (spec 0010) and the assignee's work (spec 0011)
/// (docs/conventions.md, Error handling).</summary>
public static class RequestErrors
{
    public const string NotAllowedTitle = "Yetki yok";
    public const string ChangedTitle = "Talep değişti";

    /// <summary>R-2: the user sees the request but may not assign it (not its unit's manager).</summary>
    public static readonly Error NotAllowed = new("assignment_not_allowed", "Bu talebi atama yetkiniz yok.");

    /// <summary>R-7: the request changed after the detail was read.</summary>
    public static readonly Error Changed = new("request_changed", "Talep bu arada değişti. Güncel hâli gösteriliyor.");

    /// <summary>R-4 / G2: the person is not an active staff member of the request's unit (any more).</summary>
    public const string NotAssignable = "Seçilen kişi bu talebe atanamaz.";

    /// <summary>R-5: the request is already assigned to that person.</summary>
    public const string SameAssignee = "Talep zaten bu kişiye atanmış.";

    /// <summary>R-5 / BR-2: the status does not allow an assignment.</summary>
    public const string StatusNotAssignable = "Talep bu durumda atanamaz.";

    /// <summary>Spec 0011, R-4: the user sees the request but is not the assignee working on it.</summary>
    public static readonly Error StatusChangeNotAllowed = new("status_change_not_allowed", "Bu talebin durumunu değiştirme yetkiniz yok.");

    /// <summary>Spec 0011, R-4 / G3 (BR-2): only Atandı → İşlemde and İşlemde → Tamamlandı exist.</summary>
    public const string TransitionNotAllowed = "Talep bu durumda bu işlem yapılamaz.";
}
