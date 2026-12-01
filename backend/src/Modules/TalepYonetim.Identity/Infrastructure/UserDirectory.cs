using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Contracts;

namespace TalepYonetim.Identity.Infrastructure;

internal sealed class UserDirectory(IdentityDbContext db) : IUserDirectory
{
    public async Task<Guid?> FindDepartmentIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (Guid?)u.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);
}
