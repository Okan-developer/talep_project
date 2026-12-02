using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0004, R-8: one request by its number, through the visibility filter. Someone else's request,
/// a missing one and a malformed number all come back as <c>null</c> — the caller cannot tell them
/// apart (AC-13).
/// </summary>
public sealed class RequestDetailQuery(RequestsDbContext db, ICategoryCatalog categories)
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
            .SingleOrDefaultAsync(r => r.Number == key, cancellationToken);
        if (request is null)
        {
            return null;
        }

        var category = await categories.FindAsync(request.CategoryId, cancellationToken);
        return ToView(request, category?.Name ?? string.Empty);
    }

    internal static RequestDetailView ToView(Request request, string categoryName) => new(
        request.Number,
        request.Title,
        request.Description,
        request.ItUnit,
        categoryName,
        request.Priority,
        request.Status,
        request.CreatedAt,
        request.History
            .OrderBy(h => h.OccurredAt)
            .ThenBy(h => h.Id)
            .Select(h => new RequestHistoryView(h.OccurredAt, h.Kind, h.ActorName, h.Status))
            .ToArray());
}
