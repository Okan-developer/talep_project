using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0010, R-3: "Birim Talepleri" — every request of the unit the user manages, in every status, newest first,
/// 20 a page. A user who manages no unit gets an empty page with no unit.
/// </summary>
public sealed class UnitRequestsQuery(RequestsDbContext db, ICategoryCatalog categories, IItUnitDirectory units)
{
    public const int PageSize = MyRequestsQuery.PageSize;

    /// <param name="page">1-based; the caller rejects anything below 1. A page past the end is empty.</param>
    public async Task<UnitRequestPageView> ExecuteAsync(int page, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        if (actor.ManagedUnit is not { } unit)
        {
            return new UnitRequestPageView([], page, PageSize, 0, null);
        }

        // through the visibility filter like every request query (BR-17), then the unit
        var requests = db.Requests.AsNoTracking().VisibleTo(actor).Where(r => r.ItUnit == unit);
        var total = await requests.CountAsync(cancellationToken);

        var offset = (long)(page - 1) * PageSize;
        var rows = offset >= total
            ? []
            : await requests
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Number)
                .Skip((int)offset)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

        var people = rows.Select(r => r.RequesterId)
            .Concat(rows.Where(r => r.AssigneeId is not null).Select(r => r.AssigneeId!.Value))
            .Distinct()
            .ToArray();
        var names = await units.NamesOfAsync(people, cancellationToken);
        var categoryNames = (await categories.ListAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        var items = rows
            .Select(r => new UnitRequestSummaryView(
                r.Number,
                r.Title,
                categoryNames.GetValueOrDefault(r.CategoryId, string.Empty),
                names.GetValueOrDefault(r.RequesterId, string.Empty),
                r.Priority,
                r.Status,
                r.AssigneeId is { } id ? names.GetValueOrDefault(id, string.Empty) : null,
                r.CreatedAt))
            .ToArray();
        return new UnitRequestPageView(items, page, PageSize, total, unit);
    }
}
