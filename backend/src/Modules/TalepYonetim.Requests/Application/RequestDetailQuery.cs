using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0004, R-8: one request by its number, through the visibility filter. A request the user may not see,
/// a missing one and a malformed number all come back as <c>null</c> — the caller cannot tell them
/// apart (AC-13; spec 0010, R-2).
/// </summary>
public sealed class RequestDetailQuery(RequestsDbContext db, ICategoryCatalog categories, IItUnitDirectory units)
{
    public async Task<RequestDetailView?> ExecuteAsync(string number, Actor actor, CancellationToken cancellationToken)
    {
        if (!RequestNumber.TryParse(number, out var parsed))
        {
            return null;
        }

        var key = parsed.ToString();
        var request = await db.Requests.AsNoTracking()
            .VisibleTo(actor)
            .Include(r => r.History)
            .Include(r => r.Comments)
            .AsSplitQuery()
            .SingleOrDefaultAsync(r => r.Number == key, cancellationToken);
        if (request is null)
        {
            return null;
        }

        return await ViewAsync(request, actor, cancellationToken);
    }

    /// <summary>The detail of a request already through the visibility filter, as <paramref name="actor"/> sees it.</summary>
    internal async Task<RequestDetailView> ViewAsync(Request request, Actor actor, CancellationToken cancellationToken)
    {
        var category = await categories.FindAsync(request.CategoryId, cancellationToken);
        string? assigneeName = null;
        if (request.AssigneeId is { } assigneeId)
        {
            var names = await units.NamesOfAsync([assigneeId], cancellationToken);
            assigneeName = names.GetValueOrDefault(assigneeId, string.Empty);
        }

        return ToView(request, category?.Name ?? string.Empty, assigneeName, actor);
    }

    /// <param name="assigneeName">The assignee's current name; ignored when the request is not assigned.</param>
    /// <remarks>
    /// The one place a detail is built — the detail itself, and the answer to an assignment, a status change and a
    /// comment — so the one place internal notes and their lines are left out for a viewer without an IT role
    /// (spec 0012, R-4; plan 0012, Risk 3).
    /// </remarks>
    internal static RequestDetailView ToView(Request request, string categoryName, string? assigneeName, Actor actor)
    {
        var internalNotes = Request.SeesInternalNotes(actor);
        return new(
        request.Number,
        request.Title,
        request.Description,
        request.ItUnit,
        categoryName,
        request.Priority,
        request.Status,
        request.CreatedAt,
        request.AssigneeId is { } id ? new RequestPersonView(id, assigneeName ?? string.Empty) : null,
        request.Version,
        actor.Manages(request.ItUnit) && request.AcceptsAssignment,
        actor.IsStaffOf(request.ItUnit) && request.AcceptsClaim,
        request.IsWorkedOnBy(actor) && request.NextWorkStatus == RequestStatus.InProgress,
        request.IsWorkedOnBy(actor) && request.NextWorkStatus == RequestStatus.Completed,
        request.IsWorkedOnBy(actor) && request.AcceptsRelease,
        request.AcceptsComments,
        request.AcceptsComments && internalNotes,
        request.History
            .Where(h => internalNotes || h.Kind != HistoryKind.InternalNoteAdded)
            .OrderBy(h => h.OccurredAt)
            .ThenBy(h => h.Id)
            .Select(h => new RequestHistoryView(h.OccurredAt, h.Kind, h.ActorName, h.Status, h.AssigneeName, h.PreviousAssigneeName))
            .ToArray(),
        request.Comments
            .Where(c => internalNotes || c.Kind != CommentKind.InternalNote)
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Select(c => new RequestCommentView(c.CreatedAt, c.AuthorName, c.Kind, c.Body))
            .ToArray());
    }
}
