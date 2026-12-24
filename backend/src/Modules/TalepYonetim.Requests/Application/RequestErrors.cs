using TalepYonetim.Requests.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>Turkish business errors of request assignment (spec 0010), the assignee's work (spec 0011) and comments (spec 0012)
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

    /// <summary>Spec 0020, R-3: the request is assigned, or not "Birime İletildi".</summary>
    public const string StatusNotClaimable = "Talep bu durumda üstlenilemez.";

    /// <summary>Spec 0023, R-3 / G1: the user sees the request but is not its assignee, staff of its unit.</summary>
    public static readonly Error ReleaseNotAllowed = new("release_not_allowed", "Bu talebi bırakma yetkiniz yok.");

    /// <summary>Spec 0023, R-3 / S2 (BR-2): only an "Atandı" request is released.</summary>
    public const string StatusNotReleasable = "Talep bu durumda bırakılamaz.";

    /// <summary>Spec 0011, R-4: the user sees the request but is not the assignee working on it.</summary>
    public static readonly Error StatusChangeNotAllowed = new("status_change_not_allowed", "Bu talebin durumunu değiştirme yetkiniz yok.");

    /// <summary>Spec 0011, R-4 / G3 (BR-2): only Atandı → İşlemde and İşlemde → Tamamlandı exist.</summary>
    public const string TransitionNotAllowed = "Talep bu durumda bu işlem yapılamaz.";

    public const string CommentsClosedTitle = "Yorum yazılamaz";

    /// <summary>Spec 0012, R-4: an internal note from a user without an IT role.</summary>
    public static readonly Error InternalNoteNotAllowed = new("internal_note_not_allowed", "Dahili not yazma yetkiniz yok.");

    /// <summary>Spec 0012, R-5: the request is "Kapatıldı", "Reddedildi" or "İptal Edildi".</summary>
    public static readonly Error CommentsClosed = new("comments_closed", "Bu talebe yorum yazılamaz.");

    /// <summary>Spec 0012, R-2.</summary>
    public const string CommentRequired = "Yorum boş olamaz.";

    /// <summary>Spec 0012, R-2.</summary>
    public const string CommentTooLong = "Yorum en fazla 2000 karakter olabilir.";

    /// <summary>Spec 0012, R-7 / AC-7: the resolution note's own words for the same rule.</summary>
    public const string ResolutionNoteTooLong = "Çözüm notu en fazla 2000 karakter olabilir.";

    /// <summary>Plan 0012, Risk 5: a resolution note sent with "İşleme al".</summary>
    public const string ResolutionNoteOnlyOnCompletion = "Çözüm notu yalnızca tamamlarken yazılır.";

    /// <summary>The field error of a comment's text, or <c>null</c> when it can be written (R-2).</summary>
    public static string? CommentProblem(string? body) => CommentText.Check(body) switch
    {
        CommentTextProblem.Empty => CommentRequired,
        CommentTextProblem.TooLong => CommentTooLong,
        CommentTextProblem.InvalidCharacter => ValidationMessages.InvalidCharacter,
        _ => null,
    };

    /// <summary>
    /// The field error of an optional resolution note, or <c>null</c>: blank is no note (G3), any other text follows
    /// the comment rules, and only a completion takes one (plan 0012, Risk 5).
    /// </summary>
    public static string? ResolutionNoteProblem(string? note, bool completing) =>
        CommentText.IsBlank(note) ? null
        : !completing ? ResolutionNoteOnlyOnCompletion
        : CommentText.Check(note) switch
        {
            CommentTextProblem.TooLong => ResolutionNoteTooLong,
            CommentTextProblem.InvalidCharacter => ValidationMessages.InvalidCharacter,
            _ => null,
        };
}
