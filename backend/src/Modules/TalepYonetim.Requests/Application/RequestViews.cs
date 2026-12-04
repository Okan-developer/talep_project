using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Application;

/// <summary>A row of "Taleplerim" (spec 0004, R-7).</summary>
public sealed record RequestSummaryView(
    string Number,
    string Title,
    ItUnit ItUnit,
    string CategoryName,
    Priority Priority,
    RequestStatus Status,
    DateTimeOffset CreatedAt);

/// <summary>
/// One page of "Taleplerim": at most <see cref="PageSize"/> rows, newest first. <see cref="TotalCount"/>
/// counts the requests that match the status and the search; <see cref="HasAnyRequest"/> says whether the
/// user has any request at all, so the screen tells "no match" from "no request yet" (spec 0009, AC-7).
/// </summary>
public sealed record RequestPageView(RequestSummaryView[] Items, int Page, int PageSize, int TotalCount, bool HasAnyRequest);

/// <summary>A history line of the request detail (spec 0004, R-8).</summary>
public sealed record RequestHistoryView(DateTimeOffset OccurredAt, HistoryKind Kind, string ActorName, RequestStatus Status);

/// <summary>The request detail (spec 0004, R-8).</summary>
public sealed record RequestDetailView(
    string Number,
    string Title,
    string Description,
    ItUnit ItUnit,
    string CategoryName,
    Priority Priority,
    RequestStatus Status,
    DateTimeOffset CreatedAt,
    RequestHistoryView[] History);
