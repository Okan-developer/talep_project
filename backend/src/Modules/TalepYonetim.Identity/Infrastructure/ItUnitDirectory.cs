using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Application;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Identity.Domain;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>
/// Spec 0010, R-1: the one place that turns roles and departments into IT unit membership. A manager is matched
/// by the department's fixed id, not its name (plan 0010, Risk 2).
/// </summary>
internal sealed class ItUnitDirectory(IdentityDbContext db) : IItUnitDirectory
{
    /// <summary>The IT roles (docs/domain.md, Dahili Not; docs/security.md): they read and write internal notes (spec 0012, R-4).</summary>
    private static readonly HashSet<string> ItRoles = new([Roles.SoftwareStaff, Roles.SystemStaff, Roles.ItUnitManager, Roles.Admin], StringComparer.Ordinal);

    public async Task<ItUnitStanding> StandingOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new { u.DepartmentId })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return ItUnitStanding.None;
        }

        var roles = await db.UserRoles.AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
            .ToListAsync(cancellationToken);

        ItUnit? managed = roles.Contains(Roles.ItUnitManager, StringComparer.Ordinal) ? UnitOfDepartment(user.DepartmentId) : null;
        var staff = new List<ItUnit>(2);
        if (roles.Contains(Roles.SoftwareStaff, StringComparer.Ordinal))
        {
            staff.Add(ItUnit.Software);
        }

        if (roles.Contains(Roles.SystemStaff, StringComparer.Ordinal))
        {
            staff.Add(ItUnit.System);
        }

        return new ItUnitStanding(managed, staff, roles.Any(ItRoles.Contains));
    }

    public async Task<IReadOnlyList<StaffMember>> ListStaffAsync(ItUnit unit, CancellationToken cancellationToken) =>
        await Staff(unit)
            .OrderBy(u => EF.Functions.Collate(u.FullName, UserListQuery.TurkishCollation))
            .ThenBy(u => EF.Functions.Collate(u.Email!, UserListQuery.TurkishCollation))
            .ThenBy(u => u.Id)
            .Select(u => new StaffMember(u.Id, u.FullName, u.Email ?? string.Empty))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AssigneeChoice>> ListAssigneeChoicesAsync(ItUnit unit, IReadOnlyCollection<Guid> assignedIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assignedIds);
        var role = StaffRoleOf(unit);
        return await db.Users.AsNoTracking()
            .Select(u => new
            {
                User = u,
                IsStaff = u.IsActive && db.UserRoles.Any(ur => ur.UserId == u.Id
                    && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)),
            })
            .Where(x => x.IsStaff || assignedIds.Contains(x.User.Id))
            .OrderBy(x => EF.Functions.Collate(x.User.FullName, UserListQuery.TurkishCollation))
            .ThenBy(x => EF.Functions.Collate(x.User.Email!, UserListQuery.TurkishCollation))
            .ThenBy(x => x.User.Id)
            .Select(x => new AssigneeChoice(x.User.Id, x.User.FullName, x.User.Email ?? string.Empty, x.IsStaff))
            .ToListAsync(cancellationToken);
    }

    public async Task<StaffMember?> FindStaffAsync(Guid userId, ItUnit unit, CancellationToken cancellationToken) =>
        await Staff(unit)
            .Where(u => u.Id == userId)
            .Select(u => new StaffMember(u.Id, u.FullName, u.Email ?? string.Empty))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> ListManagersAsync(ItUnit unit, CancellationToken cancellationToken)
    {
        var departmentId = DepartmentOf(unit);
        return await db.Users.AsNoTracking()
            .Where(u => u.IsActive && u.DepartmentId == departmentId)
            .Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id
                && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.ItUnitManager)))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> ActiveAmongAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        if (userIds.Count == 0)
        {
            return [];
        }

        return await db.Users.AsNoTracking()
            .Where(u => u.IsActive && userIds.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
    }

    private static Guid DepartmentOf(ItUnit unit) => unit switch
    {
        ItUnit.Software => DemoDepartments.ItSoftwareId,
        ItUnit.System => DemoDepartments.ItSystemId,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown IT unit."),
    };

    private static ItUnit? UnitOfDepartment(Guid departmentId) =>
        departmentId == DemoDepartments.ItSoftwareId ? ItUnit.Software
        : departmentId == DemoDepartments.ItSystemId ? ItUnit.System
        : null;

    private static string StaffRoleOf(ItUnit unit) => unit switch
    {
        ItUnit.Software => Roles.SoftwareStaff,
        ItUnit.System => Roles.SystemStaff,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown IT unit."),
    };

    private IQueryable<AppUser> Staff(ItUnit unit)
    {
        var role = StaffRoleOf(unit);
        return db.Users.AsNoTracking()
            .Where(u => u.IsActive)
            .Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id
                && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
    }
}
