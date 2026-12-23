using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>The body of a claim (spec 0020, R-3): the request's <c>version</c> from the detail the screen shows.</summary>
public sealed record ClaimRequestInput(uint? Version);

/// <summary>
/// Spec 0020, R-1…R-6 (BR-11): a staff member of the request's unit assigns a forwarded, unassigned request to
/// themselves. Visibility first (BR-17), then the unit's staff role, the version, the status. The claim is an
/// assignment by and to the claimer: the same history line, the same <see cref="RequestAssigned"/> event (audit
/// entry, notifications), all in one transaction, all or none (BR-14). A request changed since the screen read it
/// — before or while this runs — is refused, never overwritten (R-4).
/// </summary>
public sealed class ClaimRequestHandler(
    RequestsDbContext db,
    IItUnitDirectory units,
    RequestDetailQuery details,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public async Task<AssignOutcome> HandleAsync(string number, ClaimRequestInput input, Actor actor, CancellationToken cancellationToken)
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

        if (!actor.IsStaffOf(request.ItUnit))
        {
            return Fail(RequestErrors.NotAllowed); // G2: the assignment's refusal
        }

        if (input.Version is null)
        {
            return Invalid("version", ValidationMessages.RequiredField); // G3
        }

        if (input.Version != request.Version)
        {
            return Fail(RequestErrors.Changed);
        }

        if (!request.AcceptsClaim)
        {
            return Invalid("status", RequestErrors.StatusNotClaimable);
        }

        // The staff role was read with the actor; this reads the current name and that the user is still active.
        var self = await units.FindStaffAsync(actor.UserId, request.ItUnit, cancellationToken);
        if (self is null)
        {
            return Fail(RequestErrors.NotAllowed);
        }

        var previousStatus = request.Status;
        var now = timeProvider.GetUtcNow();
        if (request.Claim(new Assignee(self.UserId, self.FullName), actor, now) is not null)
        {
            return Invalid("status", RequestErrors.StatusNotClaimable);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            try
            {
                // The UPDATE carries the version read above: the second of two simultaneous claims touches no row.
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Fail(RequestErrors.Changed);
            }

            await events.PublishAsync(
                new RequestAssigned(
                    request.Id,
                    request.Number,
                    actor.UserId,
                    null,
                    null,
                    self.UserId,
                    self.FullName,
                    ContractNames.Of(previousStatus),
                    ContractNames.Of(request.Status),
                    now,
                    request.Title,
                    request.RequesterId,
                    request.ItUnit,
                    ByClaim: true),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new AssignOutcome(await details.ViewAsync(request, actor, cancellationToken), null, null, false);
    }

    private static AssignOutcome NotFound() => new(null, null, null, true);

    private static AssignOutcome Fail(Error error) => new(null, null, error, false);

    private static AssignOutcome Invalid(string field, string message) =>
        new(null, new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] }, null, false);
}
