using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.Identity.Application;

/// <summary>A demo user as the Development login screen lists them (spec 0002, R-5; spec 0005, R-10).</summary>
public sealed record DemoUserView(string FullName, string Email, IReadOnlyList<string> Roles, string Password);

/// <summary>
/// Spec 0005, R-10: the demo users as they are now in the database, so a system administrator's change
/// (name, roles) shows on the login screen; deactivated ones are left out. In the order of
/// <see cref="DemoUsers.All"/>.
/// </summary>
public sealed class DemoUserListQuery(IdentityDbContext db)
{
    public async Task<IReadOnlyList<DemoUserView>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var emails = DemoUsers.All.Select(d => d.Email).ToArray();
        var users = await db.Users.AsNoTracking()
            .Where(u => u.IsActive && emails.Contains(u.Email!))
            .Select(u => new { u.Id, u.FullName, u.Email })
            .ToListAsync(cancellationToken);
        var roles = await UserListQuery.RolesOfAsync(db, users.Select(u => u.Id).ToArray(), cancellationToken);
        var order = emails.Select((email, index) => (email, index)).ToDictionary(p => p.email, p => p.index, StringComparer.Ordinal);

        return users
            .OrderBy(u => order[u.Email!])
            .Select(u => new DemoUserView(u.FullName, u.Email!, roles.GetValueOrDefault(u.Id, []), DemoUsers.Password))
            .ToArray();
    }
}
