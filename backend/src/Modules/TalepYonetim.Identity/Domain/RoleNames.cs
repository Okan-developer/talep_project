namespace TalepYonetim.Identity.Domain;

/// <summary>
/// The Turkish names of the role codes (docs/domain.md, Roller): one source for the audit text and the
/// user list (spec 0005, R-2 / R-8). The frontend shows the same names (`shared/i18n/tr.ts`).
/// </summary>
public static class RoleNames
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.Ordinal)
    {
        [Roles.Requester] = "Talep Sahibi",
        [Roles.DepartmentManager] = "Birim Yöneticisi",
        [Roles.SoftwareStaff] = "BT Yazılım Personeli",
        [Roles.SystemStaff] = "BT Sistem Personeli",
        [Roles.ItUnitManager] = "BT Birim Yöneticisi",
        [Roles.Admin] = "Sistem Yöneticisi",
    };

    /// <summary>The Turkish name of <paramref name="code"/>; an unknown code is shown as it is.</summary>
    public static string Of(string code) => Map.TryGetValue(code, out var name) ? name : code;

    /// <summary>The codes in <see cref="Roles.All"/> order, as Turkish names joined by commas.</summary>
    public static string Describe(IEnumerable<string> codes) =>
        string.Join(", ", Roles.InCanonicalOrder(codes).Select(Of));
}
