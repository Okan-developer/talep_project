namespace TalepYonetim.Identity.Domain;

/// <summary>Why a user-administration change is refused (spec 0005, R-7).</summary>
public enum AdminGuardViolation
{
    /// <summary>A system administrator tried to deactivate themselves.</summary>
    DeactivateSelf,

    /// <summary>A system administrator tried to remove their own Admin role.</summary>
    RemoveOwnAdminRole,

    /// <summary>The change would leave no active Admin.</summary>
    LastActiveAdmin,
}

/// <summary>
/// Spec 0005, R-7: the lock-out guard. Pure rules; the caller counts the active Admins under the
/// user-administration lock, so two concurrent changes cannot both see "two Admins" (plan 0005, Risk 2).
/// </summary>
public static class UserAdministrationRules
{
    /// <summary>Changing the roles of <paramref name="target"/> from <paramref name="rolesBefore"/> to <paramref name="rolesAfter"/>.</summary>
    /// <param name="activeAdminCount">Active users holding Admin now, the target included if they are one.</param>
    public static AdminGuardViolation? CheckRoleChange(
        Guid actorId,
        Guid target,
        bool targetIsActive,
        IEnumerable<string> rolesBefore,
        IEnumerable<string> rolesAfter,
        int activeAdminCount)
    {
        var wasAdmin = rolesBefore.Contains(Roles.Admin, StringComparer.Ordinal);
        var staysAdmin = rolesAfter.Contains(Roles.Admin, StringComparer.Ordinal);
        if (!wasAdmin || staysAdmin)
        {
            return null;
        }

        if (actorId == target)
        {
            return AdminGuardViolation.RemoveOwnAdminRole;
        }

        return targetIsActive && activeAdminCount <= 1 ? AdminGuardViolation.LastActiveAdmin : null;
    }

    /// <summary>Deactivating <paramref name="target"/>.</summary>
    /// <param name="activeAdminCount">Active users holding Admin now, the target included if they are one.</param>
    public static AdminGuardViolation? CheckDeactivation(Guid actorId, Guid target, bool targetIsAdmin, int activeAdminCount)
    {
        if (actorId == target)
        {
            return AdminGuardViolation.DeactivateSelf;
        }

        return targetIsAdmin && activeAdminCount <= 1 ? AdminGuardViolation.LastActiveAdmin : null;
    }
}
