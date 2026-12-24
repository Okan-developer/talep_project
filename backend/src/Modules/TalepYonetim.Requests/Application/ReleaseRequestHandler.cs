using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>The body of a release (spec 0023, R-3): the request's <c>version</c> from the detail the screen shows.</summary>
public sealed record ReleaseRequestInput(uint? Version);

/// <summary>What a release did: the detail as it is now, or field errors, a refusal, or "not found".</summary>
public sealed record ReleaseOutcome(RequestDetailView? Released, IDictionary<string, string[]>? Errors, Error? Failure, bool NotFound);

/// <summary>
/// Spec 0023, R-1…R-6: the assignee, still staff of the request's unit, gives an "Atandı" request back to its unit.
/// Visibility first (BR-17), then the assignee rule (BR-12), the version, the status. The status change, the history
/// line, the audit entry and the notifications are written in one transaction, all or none (BR-14). A request changed
/// since the screen read it — before or while this runs — is refused, never overwritten (R-4).
/// </summary>
public sealed class ReleaseRequestHandler(
    RequestsDbContext db,
    RequestDetailQuery details,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public async Task<ReleaseOutcome> HandleAsync(string number, ReleaseRequestInput input, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actor);

        if (!RequestNumber.TryParse(number, out var parsed))
        {
            return NotFound();
        }

        // Visibility first: a request the user cannot see is "not found", whatever the body says (BR-17; G1).
        var key = parsed.ToString();
        var request = await db.Requests
            .VisibleTo(actor)
            .Include(r => r.History)
            .Include(r => r.Comments) // the answer is the detail, comments included (spec 0012)
            .AsSplitQuery()
            .SingleOrDefaultAsync(r => r.Number == key, cancellationToken);
        if (request is null)
        {
            return NotFound();
        }

        // R-1 / G1: only the assignee, still staff of the request's unit (the BR-12 rule of the work steps)
        if (!request.IsWorkedOnBy(actor))
        {
            return Fail(RequestErrors.ReleaseNotAllowed);
        }

        if (input.Version is null)
        {
            return Invalid("version", ValidationMessages.RequiredField); // G5
        }

        if (input.Version != request.Version)
        {
            return Fail(RequestErrors.Changed);
        }

        if (!request.AcceptsRelease)
        {
            return Invalid("status", RequestErrors.StatusNotReleasable);
        }

        var previousStatus = request.Status;
        var now = timeProvider.GetUtcNow();
        if (request.Release(actor, now) is not null)
        {
            return Invalid("status", RequestErrors.StatusNotReleasable);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            try
            {
                // The UPDATE carries the version read above: of a release and a simultaneous change the second touches
                // no row (R-4).
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Fail(RequestErrors.Changed);
            }

            await events.PublishAsync(
                new RequestReleased(
                    request.Id,
                    request.Number,
                    actor.UserId,
                    ContractNames.Of(previousStatus),
                    ContractNames.Of(request.Status),
                    now,
                    request.Title,
                    request.RequesterId,
                    request.ItUnit),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new ReleaseOutcome(await details.ViewAsync(request, actor, cancellationToken), null, null, false);
    }

    private static ReleaseOutcome NotFound() => new(null, null, null, true);

    private static ReleaseOutcome Fail(Error error) => new(null, null, error, false);

    private static ReleaseOutcome Invalid(string field, string message) =>
        new(null, new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] }, null, false);
}
