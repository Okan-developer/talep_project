using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Application;

/// <summary>
/// Spec 0009, R-1 / R-2 and spec 0013, R-1 / R-2: an optional status and an optional search term of a request
/// list (Taleplerim, Bana Atanan İşler). The caller has validated both: the status is a known one, the term is
/// trimmed, at most <see cref="SearchMax"/> characters, and empty means no search.
/// </summary>
public sealed record RequestListFilter(RequestStatus? Status, string? Search)
{
    /// <summary>Spec 0009, R-2: the longest search term.</summary>
    public const int SearchMax = 100;

    /// <summary>
    /// The PostgreSQL ICU collation for Turkish. The same value as Identity's user search
    /// (<c>UserListQuery.TurkishCollation</c>); modules do not reference each other (plan 0009, Risk 1).
    /// </summary>
    public const string TurkishCollation = "tr-x-icu";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static RequestListFilter None { get; } = new(null, null);

    public bool IsEmpty => Status is null && string.IsNullOrEmpty(Search);

    /// <summary>
    /// <paramref name="requests"/> narrowed to this status and search. Applied after the visibility filter, so it
    /// only ever narrows what the user may see (spec 0009, R-6; spec 0013, R-6).
    /// </summary>
    public IQueryable<Request> Apply(IQueryable<Request> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (Status is { } status)
        {
            requests = requests.Where(r => r.Status == status);
        }

        if (!string.IsNullOrEmpty(Search))
        {
            // tr-TR lower case on both sides: "istanbul" finds "İSTANBUL", "ışık" finds "IŞIK", "i" does not
            // find "I" (R-2). Contains is a substring match with no wildcards (strpos, not LIKE), so "%" and
            // "_" are plain characters. The description takes no part.
            var lowered = Search.ToLower(Turkish);

            // Translated to SQL, never run in .NET: lower() takes its case rules from the Turkish ICU
            // collation, which the analyzers cannot see.
#pragma warning disable CA1304, CA1311, CA1862
            requests = requests.Where(r =>
                EF.Functions.Collate(r.Number, TurkishCollation).ToLower().Contains(lowered)
                || EF.Functions.Collate(r.Title, TurkishCollation).ToLower().Contains(lowered));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return requests;
    }
}
