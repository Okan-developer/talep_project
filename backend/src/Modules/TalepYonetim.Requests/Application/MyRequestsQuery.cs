using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0009, R-1 / R-2: an optional status and an optional search term. The caller has validated both:
/// the status is a known one, the term is trimmed, at most <see cref="MyRequestsQuery.SearchMax"/>
/// characters, and empty means no search.
/// </summary>
public sealed record MyRequestsFilter(RequestStatus? Status, string? Search)
{
    public bool IsEmpty => Status is null && string.IsNullOrEmpty(Search);
}

/// <summary>Spec 0004, R-7 and spec 0009: the signed-in user's own requests, newest first, 20 a page.</summary>
public sealed class MyRequestsQuery(RequestsDbContext db, ICategoryCatalog categories)
{
    /// <summary>Fixed; a client cannot ask for another size (G3).</summary>
    public const int PageSize = 20;

    /// <summary>Spec 0009, R-2: the longest search term.</summary>
    public const int SearchMax = 100;

    /// <summary>
    /// The PostgreSQL ICU collation for Turkish. The same value as Identity's user search
    /// (<c>UserListQuery.TurkishCollation</c>); modules do not reference each other (plan 0009, Risk 1).
    /// </summary>
    public const string TurkishCollation = "tr-x-icu";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="page">1-based; the caller rejects anything below 1. A page past the end is empty.</param>
    public async Task<RequestPageView> ExecuteAsync(MyRequestsFilter filter, int page, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);

        // The visibility filter comes first: the status and the search only ever narrow the user's own
        // requests, so no combination reaches another user's (spec 0009, R-6). "Taleplerim" lists the requests
        // the user created, whatever else their roles let them see (spec 0010, R-2; spec 0009, AC-8).
        var me = actor.UserId;
        var mine = db.Requests.AsNoTracking().VisibleTo(actor).Where(r => r.RequesterId == me);
        var matching = Filtered(mine, filter);
        var total = await matching.CountAsync(cancellationToken);
        var hasAny = filter.IsEmpty ? total > 0 : await mine.AnyAsync(cancellationToken);

        // long: (page - 1) * PageSize overflows an int from page 107374184 on (review 0004 round 1 M-1)
        var offset = (long)(page - 1) * PageSize;
        var rows = offset >= total
            ? []
            : await matching
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Number)
                .Skip((int)offset)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

        var names = (await categories.ListAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        var items = rows
            .Select(r => new RequestSummaryView(
                r.Number, r.Title, r.ItUnit, names.GetValueOrDefault(r.CategoryId, string.Empty), r.Priority, r.Status, r.CreatedAt))
            .ToArray();
        return new RequestPageView(items, page, PageSize, total, hasAny);
    }

    private static IQueryable<Request> Filtered(IQueryable<Request> requests, MyRequestsFilter filter)
    {
        if (filter.Status is { } status)
        {
            requests = requests.Where(r => r.Status == status);
        }

        if (!string.IsNullOrEmpty(filter.Search))
        {
            // tr-TR lower case on both sides: "istanbul" finds "İSTANBUL", "ışık" finds "IŞIK", "i" does not
            // find "I" (R-2). Contains is a substring match with no wildcards (strpos, not LIKE), so "%" and
            // "_" are plain characters. The description takes no part.
            var lowered = filter.Search.ToLower(Turkish);

            // Translated to SQL, never run in .NET: lower() takes its case rules from the Turkish ICU
            // collation, which the analyzers cannot see.
#pragma warning disable CA1304, CA1311, CA1862
            requests = requests.Where(r =>
                EF.Functions.Collate(r.Number, TurkishCollation).ToLower().Contains(lowered)
                || EF.Functions.Collate(r.Title, TurkishCollation).ToLower().Contains(lowered));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return requests;
    }
}
