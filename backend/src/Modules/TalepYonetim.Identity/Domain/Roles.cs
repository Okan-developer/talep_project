namespace TalepYonetim.Identity.Domain;

/// <summary>The role codes of docs/domain.md, Roller.</summary>
public static class Roles
{
    public const string Requester = "Requester";
    public const string DepartmentManager = "DepartmentManager";
    public const string SoftwareStaff = "SoftwareStaff";
    public const string SystemStaff = "SystemStaff";
    public const string ItUnitManager = "ItUnitManager";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All =
        [Requester, DepartmentManager, SoftwareStaff, SystemStaff, ItUnitManager, Admin];

    /// <summary>Whether <paramref name="code"/> is one of the six role codes (exact, ordinal).</summary>
    public static bool IsKnown(string? code) => code is not null && All.Contains(code, StringComparer.Ordinal);

    /// <summary>Distinct codes in <see cref="All"/> order; unknown codes follow in ordinal order.</summary>
    public static IReadOnlyList<string> InCanonicalOrder(IEnumerable<string> codes)
    {
        var distinct = codes.Distinct(StringComparer.Ordinal).ToArray();
        return All.Where(r => distinct.Contains(r, StringComparer.Ordinal))
            .Concat(distinct.Where(c => !IsKnown(c)).Order(StringComparer.Ordinal))
            .ToArray();
    }
}
