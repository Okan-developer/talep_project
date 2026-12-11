using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0011, R-1: "Bana Atanan İşler" — the requests assigned to the user now, in every status, newest first,
/// 20 a page. Through the visibility filter like every request query (BR-17): an assignee who is no longer staff
/// of a request's unit does not see it here either (plan 0011, Risk 7). Spec 0013: optionally of one status and
/// matching a search term, applied after the visibility and the assignment (R-6).
/// </summary>
public sealed class AssignedToMeQuery(RequestsDbContext db, ICategoryCatalog categories, IItUnitDirectory units)
{
    public const int PageSize = MyRequestsQuery.PageSize;

    /// <param name="page">1-based; the caller rejects anything below 1. A page past the end is empty.</param>
    public async Task<AssignedRequestPageView> ExecuteAsync(RequestListFilter filter, int page, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        var me = actor.UserId;
        var assigned = db.Requests.AsNoTracking().VisibleTo(actor).Where(r => r.AssigneeId == me);

        // The status and the search only ever narrow the requests the user sees assigned to them now, so no
        // combination reaches another assignee's request (spec 0013, R-6). "Size atanmış talep yok" and "no match"
        // differ by whether any is assigned at all, unfiltered (AC-7).
        var requests = filter.Apply(assigned);
        var total = await requests.CountAsync(cancellationToken);
        var hasAny = filter.IsEmpty ? total > 0 : await assigned.AnyAsync(cancellationToken);

        var offset = (long)(page - 1) * PageSize;
        var rows = offset >= total
            ? []
            : await requests
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Number)
                .Skip((int)offset)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

        var names = await units.NamesOfAsync(rows.Select(r => r.RequesterId).Distinct().ToArray(), cancellationToken);
        var categoryNames = (await categories.ListAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        var items = rows
            .Select(r => new AssignedRequestSummaryView(
                r.Number,
                r.Title,
                categoryNames.GetValueOrDefault(r.CategoryId, string.Empty),
                names.GetValueOrDefault(r.RequesterId, string.Empty),
                r.Priority,
                r.Status,
                r.CreatedAt))
            .ToArray();
        return new AssignedRequestPageView(items, page, PageSize, total, hasAny);
    }
}
