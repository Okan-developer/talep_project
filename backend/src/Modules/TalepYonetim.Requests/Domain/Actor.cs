using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Requests.Domain;

/// <summary>
/// Who does something to a request: the signed-in user's id and name and, read from the database on each request,
/// the IT unit they manage and the IT units they work in (spec 0010, R-1).
/// </summary>
public sealed record Actor(Guid UserId, string FullName)
{
    public ItUnit? ManagedUnit { get; init; }

    public IReadOnlyCollection<ItUnit> StaffUnits { get; init; } = [];

    public bool Manages(ItUnit unit) => ManagedUnit == unit;
}
