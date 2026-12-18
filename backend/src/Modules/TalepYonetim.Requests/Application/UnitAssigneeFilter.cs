using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0017, R-1 / R-3: the "Atanan" choice of "Birim Talepleri". <see cref="Any"/> filters nothing;
/// <see cref="Unassigned"/> keeps the requests with no assignee, whatever their status; a person keeps the requests
/// whose current assignee is that person. The caller has validated the value (R-8).
/// </summary>
public sealed record UnitAssigneeFilter
{
    /// <summary>The value of the "Atanmamış" choice on the wire.</summary>
    public const string UnassignedValue = "unassigned";

    public static readonly UnitAssigneeFilter Any = new(false, null);

    public static readonly UnitAssigneeFilter Unassigned = new(true, null);

    private UnitAssigneeFilter(bool unassigned, Guid? person)
    {
        IsUnassigned = unassigned;
        PersonId = person;
    }

    public bool IsUnassigned { get; }

    public Guid? PersonId { get; }

    public bool IsAny => !IsUnassigned && PersonId is null;

    public static UnitAssigneeFilter Person(Guid id) => new(false, id);

    /// <summary>
    /// <paramref name="requests"/> narrowed to this choice. Applied after the visibility filter and the unit, so it
    /// only ever narrows the unit's requests (R-7): a person with no request of the unit gets an empty result,
    /// the same as a person who does not exist.
    /// </summary>
    public IQueryable<Request> Apply(IQueryable<Request> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (IsUnassigned)
        {
            return requests.Where(r => r.AssigneeId == null);
        }

        if (PersonId is { } id)
        {
            return requests.Where(r => r.AssigneeId == id);
        }

        return requests;
    }
}
