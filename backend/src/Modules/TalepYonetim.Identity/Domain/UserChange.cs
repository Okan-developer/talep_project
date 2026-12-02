namespace TalepYonetim.Identity.Domain;

/// <summary>The editable values of a user at one moment (spec 0005, R-4).</summary>
public sealed record UserSnapshot(string FullName, Guid DepartmentId, string DepartmentName, IReadOnlyList<string> Roles);

/// <summary>
/// Spec 0005, R-4 / R-8: what an edit changes. Only the changed fields go to the audit text, with their
/// Turkish names and before → after values; nothing else (no password, hash or token) ever does.
/// </summary>
public sealed class UserChange
{
    private UserChange(UserSnapshot before, UserSnapshot after)
    {
        Before = before;
        After = after;
        NameChanged = !string.Equals(before.FullName, after.FullName, StringComparison.Ordinal);
        DepartmentChanged = before.DepartmentId != after.DepartmentId;
        RolesChanged = !before.Roles.ToHashSet(StringComparer.Ordinal).SetEquals(after.Roles);
    }

    public UserSnapshot Before { get; }

    public UserSnapshot After { get; }

    public bool NameChanged { get; }

    public bool DepartmentChanged { get; }

    public bool RolesChanged { get; }

    /// <summary>Nothing changed: the save succeeds but writes and records nothing (R-4).</summary>
    public bool HasChanges => NameChanged || DepartmentChanged || RolesChanged;

    /// <summary>A role or department change ends the user's open sessions; a name change does not (R-6).</summary>
    public bool EndsSessions => DepartmentChanged || RolesChanged;

    public static UserChange Between(UserSnapshot before, UserSnapshot after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return new UserChange(before, after);
    }

    /// <summary>The audit text, e.g. <c>Departman: Muhasebe → Finans; Roller: Talep Sahibi → Talep Sahibi, BT Birim Yöneticisi</c>.</summary>
    public string Describe()
    {
        var parts = new List<string>(3);
        if (NameChanged)
        {
            parts.Add($"Ad soyad: {Before.FullName} → {After.FullName}");
        }

        if (DepartmentChanged)
        {
            parts.Add($"Departman: {Before.DepartmentName} → {After.DepartmentName}");
        }

        if (RolesChanged)
        {
            parts.Add($"Roller: {RoleNames.Describe(Before.Roles)} → {RoleNames.Describe(After.Roles)}");
        }

        return string.Join("; ", parts);
    }

    /// <summary>The audit text of an activation change (R-8).</summary>
    public static string DescribeActivation(bool isActiveNow) =>
        isActiveNow ? "Durum: Pasif → Aktif" : "Durum: Aktif → Pasif";
}
