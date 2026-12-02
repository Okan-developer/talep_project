using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.Identity.Application;

/// <summary>The signed-in user's own account as the profile page shows it (spec 0007, R-3).</summary>
public sealed record ProfileView(string FullName, string Email, string Department, IReadOnlyList<string> Roles);

/// <summary>
/// Spec 0007, R-3 / G1: read from the user's current record, not from the access token, so a change
/// made during the session (e.g. a new name) shows the next time the page opens.
/// </summary>
public sealed class ProfileQuery(IdentityDbContext db)
{
    public async Task<ProfileView?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.FullName,
                u.Email,
                Department = db.Departments.Where(d => d.Id == u.DepartmentId).Select(d => d.Name).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            return null;
        }

        var roles = await db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
            .ToListAsync(cancellationToken);

        return new ProfileView(account.FullName, account.Email ?? string.Empty, account.Department ?? string.Empty, [.. roles.Order(StringComparer.Ordinal)]);
    }
}
