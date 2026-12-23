using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Requests.Domain;

/// <summary>
/// Who does something to a request: the signed-in user's id and name and, read from the database on each request,
/// the IT unit they manage, the IT units they work in (spec 0010, R-1) and whether they hold an IT role (spec 0012).
/// </summary>
public sealed record Actor(Guid UserId, string FullName)
{
    public ItUnit? ManagedUnit { get; init; }

    public IReadOnlyCollection<ItUnit> StaffUnits { get; init; } = [];

    /// <summary>
    /// Whether the user holds an IT role (SoftwareStaff, SystemStaff, ItUnitManager, Admin), read from the database
    /// on each request: it lets them write and read internal notes (spec 0012, R-4; plan 0012, Risk 1).
    /// </summary>
    public bool HoldsItRole { get; init; }

    public bool Manages(ItUnit unit) => ManagedUnit == unit;

    /// <summary>Whether the user is staff of <paramref name="unit"/>; managing it does not count (spec 0020, R-1).</summary>
    public bool IsStaffOf(ItUnit unit) => StaffUnits.Contains(unit);
}
