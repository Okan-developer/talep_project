using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The body of an assignment (spec 0010, R-4 / R-7): whom to assign, and the request's <c>version</c> from the
/// detail the screen shows.
/// </summary>
public sealed record AssignRequestInput(Guid? AssigneeId, uint? Version);

/// <summary>Either the assigned request, the field errors that stopped it, or a business error.</summary>
public sealed record AssignOutcome(RequestDetailView? Assigned, IDictionary<string, string[]>? Errors, Error? Failure, bool NotFound);

/// <summary>
/// Spec 0010, R-4…R-7: assigns or reassigns a request to an active staff member of its unit. The status change,
/// the history line and the audit entry are written in one transaction, all or none (BR-14). A request changed
/// since the screen read it — before or while this runs — is refused, never overwritten.
/// </summary>
public sealed class AssignRequestHandler(
    RequestsDbContext db,
    IItUnitDirectory units,
    RequestDetailQuery details,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public async Task<AssignOutcome> HandleAsync(string number, AssignRequestInput input, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actor);

        if (!RequestNumber.TryParse(number, out var parsed))
        {
            return NotFound();
        }

        // Visibility first: a request the user cannot see is "not found", whatever the body says (R-2).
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

        if (!actor.Manages(request.ItUnit))
        {
            return Fail(RequestErrors.NotAllowed);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (input.AssigneeId is null)
        {
            errors["assigneeId"] = [ValidationMessages.RequiredField];
        }

        if (input.Version is null)
        {
            errors["version"] = [ValidationMessages.RequiredField];
        }

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        if (input.Version != request.Version)
        {
            return Fail(RequestErrors.Changed);
        }

        if (!request.AcceptsAssignment)
        {
            return Invalid("status", RequestErrors.StatusNotAssignable);
        }

        var staff = await units.FindStaffAsync(input.AssigneeId!.Value, request.ItUnit, cancellationToken);
        if (staff is null)
        {
            return Invalid("assigneeId", RequestErrors.NotAssignable);
        }

        var previousAssigneeId = request.AssigneeId;
        string? previousName = null;
        if (previousAssigneeId is { } previousId)
        {
            previousName = (await units.NamesOfAsync([previousId], cancellationToken)).GetValueOrDefault(previousId, string.Empty);
        }

        var previousStatus = request.Status;
        var now = timeProvider.GetUtcNow();
        var refusal = request.Assign(new Assignee(staff.UserId, staff.FullName), previousName, actor, now);
        if (refusal is { } refused)
        {
            return refused == AssignmentRefusal.SameAssignee
                ? Invalid("assigneeId", RequestErrors.SameAssignee)
                : Invalid("status", RequestErrors.StatusNotAssignable);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            try
            {
                // The UPDATE carries the version read above: a write that came in between makes it touch no
                // row, and the second of two simultaneous assignments fails here (R-7; plan 0010, Risk 5).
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
                    previousAssigneeId,
                    previousName,
                    staff.UserId,
                    staff.FullName,
                    ContractNames.Of(previousStatus),
                    ContractNames.Of(request.Status),
                    now,
                    request.Title,
                    request.RequesterId,
                    request.ItUnit,
                    ByClaim: false),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new AssignOutcome(await details.ViewAsync(request, actor, cancellationToken), null, null, false);
    }

    private static AssignOutcome NotFound() => new(null, null, null, true);

    private static AssignOutcome Fail(Error error) => new(null, null, error, false);

    private static AssignOutcome Invalid(string field, string message) =>
        Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });

    private static AssignOutcome Invalid(IDictionary<string, string[]> errors) => new(null, errors, null, false);
}
