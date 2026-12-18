using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0010, R-3: "Birim Talepleri" — every request of the unit the user manages, in every status, newest first,
/// 20 a page. Spec 0016: optionally of one status and matching a search term, applied after the visibility and the
/// unit (R-6). Spec 0017: optionally of one assignee, or of none, with the choices of people worked out from the
/// unfiltered unit (R-2, R-7). Spec 0018: a user who manages no unit but works in one or two gets the forwarded view
/// — those units' forwarded, unassigned requests, searched only (R-3, G3, G4). A user who does neither gets an empty
/// page with no unit.
/// </summary>
public sealed class UnitRequestsQuery(RequestsDbContext db, ICategoryCatalog categories, IItUnitDirectory units)
{
    public const int PageSize = MyRequestsQuery.PageSize;

    /// <param name="page">1-based; the caller rejects anything below 1. A page past the end is empty.</param>
    public async Task<UnitRequestPageView> ExecuteAsync(
        RequestListFilter filter, UnitAssigneeFilter assignee, int page, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(assignee);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);

        // A manager keeps the manager's view, staff role or not (spec 0018, R-4, G5).
        if (actor.ManagedUnit is { } unit)
        {
            // through the visibility filter like every request query (BR-17), then the unit
            var ofUnit = db.Requests.AsNoTracking().VisibleTo(actor).Where(r => r.ItUnit == unit);

            // The status, the search and the assignee only ever narrow the unit's requests, so no combination reaches
            // another unit's request (spec 0016, R-6; spec 0017, R-7). "Biriminizde henüz talep yok" and "no match"
            // differ by whether the unit has any request at all, unfiltered (spec 0016, AC-7).
            var requests = assignee.Apply(filter.Apply(ofUnit));
            var (items, total) = await PageOfAsync(requests, page, cancellationToken);
            var hasAny = filter.IsEmpty && assignee.IsAny ? total > 0 : await ofUnit.AnyAsync(cancellationToken);
            var choices = await AssigneeChoicesAsync(ofUnit, unit, cancellationToken);
            return new UnitRequestPageView(items, page, PageSize, total, unit, hasAny, choices, UnitRequestsScope.Managed);
        }

        if (actor.StaffUnits.Count > 0)
        {
            // Through the visibility filter, then only what waits in the user's units: forwarded and unassigned
            // (spec 0018, R-1, R-3). The status and the assignee are not applied — the view has no such choice, and
            // ignoring them can only keep it as narrow as it is (R-6, G3; plan 0018, Risk 5).
            var staffUnits = actor.StaffUnits.ToArray();
            var waiting = db.Requests.AsNoTracking()
                .VisibleTo(actor)
                .Where(r => staffUnits.Contains(r.ItUnit) && r.Status == RequestStatus.ForwardedToUnit && r.AssigneeId == null);
            var search = new RequestListFilter(null, filter.Search);
            var (items, total) = await PageOfAsync(search.Apply(waiting), page, cancellationToken);
            var hasAny = search.IsEmpty ? total > 0 : await waiting.AnyAsync(cancellationToken);
            return new UnitRequestPageView(items, page, PageSize, total, null, hasAny, [], UnitRequestsScope.Forwarded);
        }

        return new UnitRequestPageView([], page, PageSize, 0, null, HasAnyInUnit: false, Assignees: [], Scope: null);
    }

    /// <summary>One page of <paramref name="requests"/>, newest first, with names; and how many there are in all.</summary>
    private async Task<(UnitRequestSummaryView[] Items, int Total)> PageOfAsync(
        IQueryable<Request> requests, int page, CancellationToken cancellationToken)
    {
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
        return (items, total);
    }

    /// <summary>
    /// Spec 0017, R-2 / R-7: the unit's active staff and everyone currently assigned to one of the unit's requests,
    /// whatever the filters, so the choices never depend on what was asked for. Nobody else: another unit's staff
    /// only when one of this unit's requests is theirs now (G1).
    /// </summary>
    private async Task<UnitAssigneeChoiceView[]> AssigneeChoicesAsync(IQueryable<Request> ofUnit, ItUnit unit, CancellationToken cancellationToken)
    {
        var assigned = await ofUnit
            .Where(r => r.AssigneeId != null)
            .Select(r => r.AssigneeId!.Value)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        var choices = await units.ListAssigneeChoicesAsync(unit, assigned, cancellationToken);
        return choices.Select(c => new UnitAssigneeChoiceView(c.UserId, c.FullName, c.Email, c.IsStaff)).ToArray();
    }
}
