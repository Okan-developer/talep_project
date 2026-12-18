using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// The one record-level visibility filter (BR-17; docs/security.md, AuthZ). Every request query — list and
/// detail — goes through it. A user sees a request when any rule holds (spec 0004, AC-13; spec 0010, R-2):
/// <list type="bullet">
/// <item>they created it, whatever their roles;</item>
/// <item>they manage its IT unit, in every status;</item>
/// <item>it is assigned to them now and they are still staff of its unit (plan 0010, Risk 4);</item>
/// <item>they are staff of its unit and it waits there, forwarded and unassigned (spec 0018, R-1).</item>
/// </list>
/// The approver and the all-requests rules arrive with the screens that need them.
/// </summary>
public static class RequestVisibility
{
    public static IQueryable<Request> VisibleTo(this IQueryable<Request> requests, Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var me = actor.UserId;
        var managesSoftware = actor.Manages(ItUnit.Software);
        var managesSystem = actor.Manages(ItUnit.System);
        var softwareStaff = actor.StaffUnits.Contains(ItUnit.Software);
        var systemStaff = actor.StaffUnits.Contains(ItUnit.System);
        return requests.Where(r =>
            r.RequesterId == me
            || (managesSoftware && r.ItUnit == ItUnit.Software)
            || (managesSystem && r.ItUnit == ItUnit.System)
            || ((r.AssigneeId == me || (r.AssigneeId == null && r.Status == RequestStatus.ForwardedToUnit))
                && ((softwareStaff && r.ItUnit == ItUnit.Software) || (systemStaff && r.ItUnit == ItUnit.System))));
    }
}
