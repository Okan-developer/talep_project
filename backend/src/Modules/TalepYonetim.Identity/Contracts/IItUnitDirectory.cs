using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Identity.Contracts;

/// <summary>
/// A user's place in the IT units (spec 0010, R-1): the unit they manage, if any, and the units they work in; and
/// whether they hold an IT role at all (SoftwareStaff, SystemStaff, ItUnitManager or Admin), which lets them read and
/// write internal notes (spec 0012, R-4). A deactivated or missing user has none of these.
/// </summary>
public sealed record ItUnitStanding(ItUnit? ManagedUnit, IReadOnlyCollection<ItUnit> StaffUnits, bool HoldsItRole = false)
{
    public static readonly ItUnitStanding None = new(null, [], false);
}

/// <summary>A user a request can be assigned to (spec 0010, R-4).</summary>
public sealed record StaffMember(Guid UserId, string FullName, string Email);

/// <summary>
/// The Identity module's public read surface for IT unit membership (spec 0010, R-1). Read from the database on
/// every call, so a change of role, department or activity applies from the user's next request.
/// </summary>
public interface IItUnitDirectory
{
    /// <summary>
    /// The unit the user manages (an IT unit manager whose department is "BT Yazılım" or "BT Sistem") and the
    /// units whose staff role they hold. Staff membership takes the role only, never the department.
    /// </summary>
    Task<ItUnitStanding> StandingOfAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The unit's active staff, by name in Turkish alphabetical order, then by e-mail.</summary>
    Task<IReadOnlyList<StaffMember>> ListStaffAsync(ItUnit unit, CancellationToken cancellationToken);

    /// <summary>The user, when they are active and hold the unit's staff role; otherwise <c>null</c>.</summary>
    Task<StaffMember?> FindStaffAsync(Guid userId, ItUnit unit, CancellationToken cancellationToken);

    /// <summary>The current full names of the users that exist; missing ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>
    /// The ids of the unit's active IT unit managers: the ItUnitManager role and the unit's department, the same match
    /// as <see cref="ItUnitStanding.ManagedUnit"/> (spec 0015, R-2).
    /// </summary>
    Task<IReadOnlyCollection<Guid>> ListManagersAsync(ItUnit unit, CancellationToken cancellationToken);

    /// <summary>The given users that exist and are active; the others are left out (spec 0015, R-2).</summary>
    Task<IReadOnlyCollection<Guid>> ActiveAmongAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
