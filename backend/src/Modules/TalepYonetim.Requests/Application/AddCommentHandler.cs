using Microsoft.EntityFrameworkCore;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The body of a comment (spec 0012, R-1 / R-4): its text and whether it is an internal note (missing means no).
/// There is no version: a comment does not change the request, so it neither waits for nor stops other changes (G1).
/// </summary>
public sealed record AddCommentInput(string? Body, bool? Internal);

/// <summary>Either the request with the comment, the field errors that stopped it, or a business error.</summary>
public sealed record AddCommentOutcome(RequestDetailView? Added, IDictionary<string, string[]>? Errors, Error? Failure, bool NotFound);

/// <summary>
/// Spec 0012, R-1…R-6 / R-8: writes a comment or an internal note with its history line, both or neither. The
/// request's own row is not written, so its version — what assignment and status changes compare — stays (G1).
/// </summary>
public sealed class AddCommentHandler(RequestsDbContext db, RequestDetailQuery details, TimeProvider timeProvider)
{
    public async Task<AddCommentOutcome> HandleAsync(string number, AddCommentInput input, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actor);

        if (!RequestNumber.TryParse(number, out var parsed))
        {
            return NotFound();
        }

        // Visibility first: a request the user cannot see is "not found", whatever the body says (R-6).
        var key = parsed.ToString();
        var request = await db.Requests
            .VisibleTo(actor)
            .Include(r => r.History)
            .Include(r => r.Comments)
            .AsSplitQuery()
            .SingleOrDefaultAsync(r => r.Number == key, cancellationToken);
        if (request is null)
        {
            return NotFound();
        }

        var isInternal = input.Internal ?? false;
        if (isInternal && !Request.SeesInternalNotes(actor))
        {
            return Fail(RequestErrors.InternalNoteNotAllowed);
        }

        if (RequestErrors.CommentProblem(input.Body) is { } problem)
        {
            return Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["body"] = [problem] });
        }

        if (request.AddComment(input.Body!, isInternal, actor, timeProvider.GetUtcNow()) is not null)
        {
            // the internal-note right was checked above: only the status is left (R-5)
            return Fail(RequestErrors.CommentsClosed);
        }

        // one SaveChanges is one transaction: the comment and its history line, both or neither (R-8)
        await db.SaveChangesAsync(cancellationToken);
        return new AddCommentOutcome(await details.ViewAsync(request, actor, cancellationToken), null, null, false);
    }

    private static AddCommentOutcome NotFound() => new(null, null, null, true);

    private static AddCommentOutcome Fail(Error error) => new(null, null, error, false);

    private static AddCommentOutcome Invalid(IDictionary<string, string[]> errors) => new(null, errors, null, false);
}
