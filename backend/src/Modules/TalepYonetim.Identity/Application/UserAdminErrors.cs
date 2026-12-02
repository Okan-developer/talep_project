using TalepYonetim.Identity.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>Turkish business errors of user administration (spec 0005; docs/conventions.md, Error handling).</summary>
public static class UserAdminErrors
{
    public const string NotFoundTitle = "Kullanıcı bulunamadı";
    public const string RefusedTitle = "İşlem yapılamadı";
    public const string ConflictTitle = "Kullanıcı değiştirildi";

    public static readonly Error NotFound = new("user_not_found", "Kullanıcı bulunamadı.");

    /// <summary>R-4 / AC-12: someone else changed the user after the edit page was opened.</summary>
    public static readonly Error ConcurrentModification = new(
        "concurrent_modification", "Bu kullanıcı siz düzenlerken değiştirildi. Sayfayı yenileyip tekrar deneyin.");

    public static readonly Error DeactivateSelf = new("cannot_deactivate_self", "Kendi hesabınızı pasifleştiremezsiniz.");

    public static readonly Error RemoveOwnAdminRole = new(
        "cannot_remove_own_admin_role", "Kendi Sistem Yöneticisi rolünüzü kaldıramazsınız.");

    public static readonly Error LastActiveAdmin = new(
        "last_active_admin", "Sistemde en az bir aktif Sistem Yöneticisi kalmalıdır.");

    public static Error For(AdminGuardViolation violation) => violation switch
    {
        AdminGuardViolation.DeactivateSelf => DeactivateSelf,
        AdminGuardViolation.RemoveOwnAdminRole => RemoveOwnAdminRole,
        AdminGuardViolation.LastActiveAdmin => LastActiveAdmin,
        _ => throw new ArgumentOutOfRangeException(nameof(violation), violation, null),
    };
}
