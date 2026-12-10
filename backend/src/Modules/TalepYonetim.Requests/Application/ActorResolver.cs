using System.Security.Claims;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The signed-in user as an <see cref="Actor"/>: id and name from the access token, IT unit membership from the
/// database on every request, so a change of role or department applies from the next request (spec 0010, R-1;
/// plan 0010, Risk 3) — the IT role behind internal notes too (spec 0012; plan 0012, Risk 1).
/// </summary>
public sealed class ActorResolver(IItUnitDirectory units)
{
    public async Task<Actor> ResolveAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var actor = Basic(principal);
        var standing = await units.StandingOfAsync(actor.UserId, cancellationToken);
        return actor with { ManagedUnit = standing.ManagedUnit, StaffUnits = standing.StaffUnits, HoldsItRole = standing.HoldsItRole };
    }

    /// <summary>Id and name only: enough where only the requester rule applies.</summary>
    public static Actor Basic(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return new Actor(
            Guid.Parse(principal.FindFirstValue(UserClaims.UserId)!),
            principal.FindFirstValue(UserClaims.FullName) ?? string.Empty);
    }
}
