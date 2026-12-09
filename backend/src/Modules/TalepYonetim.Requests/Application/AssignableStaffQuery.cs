using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;

namespace TalepYonetim.Requests.Application;

/// <summary>A person the request can be assigned to (spec 0010, R-4): id, name and e-mail.</summary>
public sealed record AssignableStaffView(Guid Id, string FullName, string Email);

/// <summary>What <see cref="AssignableStaffQuery"/> found: the people, or why there are none to show.</summary>
public sealed record AssignableStaffOutcome(IReadOnlyList<AssignableStaffView>? Staff, bool NotFound, bool NotAllowed);

/// <summary>
/// Spec 0010, R-4: the active staff of a request's unit, by name in Turkish alphabetical order, then by e-mail.
/// Like the assignment itself: a request the user cannot see is not found; one they see but whose unit they do
/// not manage is not allowed (plan 0010, Risk 6).
/// </summary>
public sealed class AssignableStaffQuery(RequestsDbContext db, IItUnitDirectory units)
{
    public async Task<AssignableStaffOutcome> ExecuteAsync(string number, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!RequestNumber.TryParse(number, out var parsed))
        {
            return new(null, NotFound: true, NotAllowed: false);
        }

        var key = parsed.ToString();
        var visible = await db.Requests.AsNoTracking()
            .VisibleTo(actor)
            .Where(r => r.Number == key)
            .Select(r => new { r.ItUnit })
            .SingleOrDefaultAsync(cancellationToken);
        if (visible is null)
        {
            return new(null, NotFound: true, NotAllowed: false);
        }

        if (!actor.Manages(visible.ItUnit))
        {
            return new(null, NotFound: false, NotAllowed: true);
        }

        var staff = await units.ListStaffAsync(visible.ItUnit, cancellationToken);
        return new(staff.Select(s => new AssignableStaffView(s.UserId, s.FullName, s.Email)).ToArray(), false, false);
    }
}
