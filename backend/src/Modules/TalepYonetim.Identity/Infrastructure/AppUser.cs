using Microsoft.AspNetCore.Identity;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>A local user (docs/security.md, AuthN: ASP.NET Core Identity). Spec 0002, R-1.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;

    public Guid DepartmentId { get; set; }

    /// <summary>A deactivated user cannot sign in or refresh a session; nothing of theirs is deleted (spec 0005, R-5).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// The version user administration writes against (spec 0005, R-4): only an edit, a deactivation or a
    /// reactivation renews it. Identity's own <c>ConcurrencyStamp</c> also moves on a failed login or a
    /// password change, which must not refuse an administrator's save (review 0005 round 1, M-2).
    /// </summary>
    public Guid AdminVersion { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Set when an administrator creates the user with a generated initial password (spec 0006, R-5); until
    /// the user changes it, every request but the password change, refresh and logout is refused (R-6).
    /// </summary>
    public bool MustChangePassword { get; set; }
}

// ASP.NET Core Identity's entity types, sub-classed so every mapped entity lives in this module's
// namespace (docs/architecture.md, Forbidden dependencies 2 — checked by ModuleBoundaryTests).
public sealed class AppRole : IdentityRole<Guid>;

public sealed class AppUserRole : IdentityUserRole<Guid>;

public sealed class AppUserClaim : IdentityUserClaim<Guid>;

public sealed class AppUserLogin : IdentityUserLogin<Guid>;

public sealed class AppRoleClaim : IdentityRoleClaim<Guid>;

public sealed class AppUserToken : IdentityUserToken<Guid>;

public sealed class AppUserPasskey : IdentityUserPasskey<Guid>;
