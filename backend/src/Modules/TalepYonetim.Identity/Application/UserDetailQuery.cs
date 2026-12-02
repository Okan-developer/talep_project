using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.Identity.Application;

/// <summary>
/// A user as the edit page shows them (spec 0005, R-4). <paramref name="Version"/> is the user's
/// administration version: every write sends it back and is refused when it no longer matches (plan 0005,
/// Risk 3; A-7).
/// </summary>
public sealed record UserDetailView(
    Guid Id,
    string FullName,
    string Email,
    Guid DepartmentId,
    string DepartmentName,
    IReadOnlyList<string> Roles,
    bool IsActive,
    string Version);

/// <summary>Spec 0005, R-4: one user for the edit page.</summary>
public sealed class UserDetailQuery(IdentityDbContext db)
{
    /// <summary>The user, or <c>null</c> when there is no such user.</summary>
    public async Task<UserDetailView?> ExecuteAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Join(db.Departments, u => u.DepartmentId, d => d.Id, (u, d) => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.DepartmentId,
                Department = d.Name,
                u.IsActive,
                u.AdminVersion,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var roles = await UserListQuery.RolesOfAsync(db, [row.Id], cancellationToken);
        return new UserDetailView(
            row.Id,
            row.FullName,
            row.Email ?? string.Empty,
            row.DepartmentId,
            row.Department,
            roles.GetValueOrDefault(row.Id, []),
            row.IsActive,
            row.AdminVersion.ToString());
    }
}
