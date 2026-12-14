using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The body of a status change (spec 0011, R-2 / R-3 / R-6): the status to move to, as its contract name
/// (<c>inProgress</c> or <c>completed</c>), and the request's <c>version</c> from the detail the screen shows. A
/// completion may carry a resolution note (spec 0012, R-7); blank means none.
/// </summary>
public sealed record ChangeStatusInput(string? Status, uint? Version, string? ResolutionNote = null);

/// <summary>Either the changed request, the field errors that stopped it, or a business error.</summary>
public sealed record ChangeStatusOutcome(RequestDetailView? Changed, IDictionary<string, string[]>? Errors, Error? Failure, bool NotFound);

/// <summary>
/// Spec 0011, R-2…R-6: the assignee moves the request "Atandı" → "İşlemde" → "Tamamlandı". The status change, the
/// history line and the audit entry — and a resolution note with its line (spec 0012, R-7 / R-8) — are written in one
/// transaction, all or none (BR-14). A request changed since
/// the screen read it — before or while this runs — is refused, never overwritten (plan 0011, Risk 3).
/// </summary>
public sealed class ChangeStatusHandler(
    RequestsDbContext db,
    RequestDetailQuery details,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public async Task<ChangeStatusOutcome> HandleAsync(string number, ChangeStatusInput input, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actor);

        if (!RequestNumber.TryParse(number, out var parsed))
        {
            return NotFound();
        }

        // Visibility first: a request the user cannot see is "not found", whatever the body says (R-4; plan 0011,
        // Risk 2). The assignee who was replaced, or lost the staff role, lands here (R-6).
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

        if (!request.IsWorkedOnBy(actor))
        {
            return Fail(RequestErrors.StatusChangeNotAllowed);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        RequestStatus target = default;
        if (string.IsNullOrEmpty(input.Status))
        {
            errors["status"] = [ValidationMessages.RequiredField];
        }
        else if (!ContractNames.TryParse(input.Status, out target))
        {
            errors["status"] = [ValidationMessages.InvalidChoice];
        }
        else if (RequestErrors.ResolutionNoteProblem(input.ResolutionNote, target == RequestStatus.Completed) is { } noteProblem)
        {
            // a field error, before the version: a refused note writes nothing (spec 0012, AC-7; plan 0012, Risk 5)
            errors["resolutionNote"] = [noteProblem];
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

        var previousStatus = request.Status;
        var now = timeProvider.GetUtcNow();
        if (request.ChangeWorkStatus(target, actor, now, input.ResolutionNote) is not null)
        {
            return Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["status"] = [RequestErrors.TransitionNotAllowed] });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            try
            {
                // The UPDATE carries the version read above: of two simultaneous changes the second fails here (R-6).
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Fail(RequestErrors.Changed);
            }

            await events.PublishAsync(
                new RequestStatusChanged(
                    request.Id,
                    request.Number,
                    actor.UserId,
                    ContractNames.Of(previousStatus),
                    ContractNames.Of(request.Status),
                    now,
                    request.Title,
                    request.RequesterId),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new ChangeStatusOutcome(await details.ViewAsync(request, actor, cancellationToken), null, null, false);
    }

    private static ChangeStatusOutcome NotFound() => new(null, null, null, true);

    private static ChangeStatusOutcome Fail(Error error) => new(null, null, error, false);

    private static ChangeStatusOutcome Invalid(IDictionary<string, string[]> errors) => new(null, errors, null, false);
}
