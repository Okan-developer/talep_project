using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Domain;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.Identity.Application;

/// <summary>A user as the user-administration list shows them (spec 0005, R-2). Roles are codes; the client names them.</summary>
public sealed record UserSummaryView(
    Guid Id, string FullName, string Email, Guid DepartmentId, string DepartmentName, IReadOnlyList<string> Roles, bool IsActive);

public sealed record UserPageView(IReadOnlyList<UserSummaryView> Items, int Page, int PageSize, int TotalCount);

/// <summary>A department as a choice (spec 0005, R-3 / R-4).</summary>
public sealed record DepartmentView(Guid Id, string Name);

/// <summary>The list's filter, as parsed by the endpoint: <c>null</c> means "Tümü".</summary>
public sealed record UserListFilter(string? Search, Guid? DepartmentId, string? Role, bool? IsActive);

/// <summary>
/// Spec 0005, R-2 / R-3: users ordered by name in Turkish alphabetical order, 20 a page, searched by any
/// part of the name or e-mail, Turkish-case-insensitively (İ/i, I/ı). The database compares with the ICU
/// Turkish collation (plan 0005, Risk 4; docs/conventions.md, Known traps).
/// </summary>
public sealed class UserListQuery(IdentityDbContext db)
{
    /// <summary>Fixed; a client cannot ask for another size.</summary>
    public const int PageSize = 20;

    /// <summary>The PostgreSQL ICU collation for Turkish.</summary>
    public const string TurkishCollation = "tr-x-icu";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="page">1-based; the caller rejects anything below 1. A page past the end is empty.</param>
    public async Task<UserPageView> ExecuteAsync(UserListFilter filter, int page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);

        var users = Filtered(filter);
        var total = await users.CountAsync(cancellationToken);
        var offset = (long)(page - 1) * PageSize;
        var rows = offset >= total
            ? []
            : await users
                .OrderBy(u => EF.Functions.Collate(u.FullName, TurkishCollation))
                .ThenBy(u => u.Email)
                .Skip((int)offset)
                .Take(PageSize)
                .Join(db.Departments, u => u.DepartmentId, d => d.Id, (u, d) => new { u.Id, u.FullName, u.Email, u.DepartmentId, Department = d.Name, u.IsActive })
                .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.Id).ToArray();
        var roles = await RolesOfAsync(db, ids, cancellationToken);
        var items = rows
            .Select(r => new UserSummaryView(
                r.Id, r.FullName, r.Email ?? string.Empty, r.DepartmentId, r.Department, roles.GetValueOrDefault(r.Id, []), r.IsActive))
            .ToArray();
        return new UserPageView(items, page, PageSize, total);
    }

    /// <summary>The six departments in Turkish alphabetical order.</summary>
    public async Task<IReadOnlyList<DepartmentView>> DepartmentsAsync(CancellationToken cancellationToken) =>
        await db.Departments.AsNoTracking()
            .OrderBy(d => EF.Functions.Collate(d.Name, TurkishCollation))
            .Select(d => new DepartmentView(d.Id, d.Name))
            .ToListAsync(cancellationToken);

    /// <summary>Each user's role codes, in <see cref="Roles.All"/> order.</summary>
    internal static async Task<Dictionary<Guid, IReadOnlyList<string>>> RolesOfAsync(
        IdentityDbContext db, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var pairs = await db.UserRoles.AsNoTracking()
            .Where(ur => userIds.Contains(ur.UserId))
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync(cancellationToken);
        return pairs
            .GroupBy(p => p.UserId)
            .ToDictionary(g => g.Key, g => Roles.InCanonicalOrder(g.Select(p => p.Name!)));
    }

    private IQueryable<AppUser> Filtered(UserListFilter filter)
    {
        var users = db.Users.AsNoTracking();
        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            // tr-TR lower case on both sides: "İSMAİL" and "ismail" find the same user. Contains is a
            // substring match with no wildcards, so "%" and "_" in the term are plain characters.
            var lowered = term.ToLower(Turkish);

            // Translated to SQL, never run in .NET: lower() takes its case rules from the Turkish ICU
            // collation, which the analyzers cannot see.
#pragma warning disable CA1304, CA1311, CA1862
            users = users.Where(u =>
                EF.Functions.Collate(u.FullName, TurkishCollation).ToLower().Contains(lowered)
                || EF.Functions.Collate(u.Email!, TurkishCollation).ToLower().Contains(lowered));
#pragma warning restore CA1304, CA1311, CA1862
        }

        if (filter.DepartmentId is { } departmentId)
        {
            users = users.Where(u => u.DepartmentId == departmentId);
        }

        if (filter.IsActive is { } isActive)
        {
            users = users.Where(u => u.IsActive == isActive);
        }

        if (filter.Role is { } role)
        {
            var holders = db.UserRoles.Join(db.Roles.Where(r => r.Name == role), ur => ur.RoleId, r => r.Id, (ur, _) => ur.UserId);
            users = users.Where(u => holders.Contains(u.Id));
        }

        return users;
    }
}
