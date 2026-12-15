using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>Spec 0004, R-7 and spec 0009: the signed-in user's own requests, newest first, 20 a page.</summary>
public sealed class MyRequestsQuery(RequestsDbContext db, ICategoryCatalog categories)
{
    /// <summary>Fixed; a client cannot ask for another size (G3).</summary>
    public const int PageSize = 20;

    /// <param name="page">1-based; the caller rejects anything below 1. A page past the end is empty.</param>
    public async Task<RequestPageView> ExecuteAsync(RequestListFilter filter, int page, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);

        // The visibility filter comes first: the status and the search only ever narrow the user's own
        // requests, so no combination reaches another user's (spec 0009, R-6). "Taleplerim" lists the requests
        // the user created, whatever else their roles let them see (spec 0010, R-2; spec 0009, AC-8).
        var me = actor.UserId;
        var mine = db.Requests.AsNoTracking().VisibleTo(actor).Where(r => r.RequesterId == me);
        var matching = filter.Apply(mine);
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
}
