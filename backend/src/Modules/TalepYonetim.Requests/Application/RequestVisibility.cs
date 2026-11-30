using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The one record-level visibility filter (BR-17; docs/security.md, AuthZ). Every request query — list
/// and detail — goes through it. Spec 0004 has the requester's rule only: a user sees the requests they
/// created, whatever their roles (AC-13). The approver, IT staff, unit manager and admin rules arrive
/// with the screens that need them.
/// </summary>
public static class RequestVisibility
{
    public static IQueryable<Request> VisibleTo(this IQueryable<Request> requests, Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return requests.Where(r => r.RequesterId == actor.UserId);
    }
}
