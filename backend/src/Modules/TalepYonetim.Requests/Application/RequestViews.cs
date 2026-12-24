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

/// <summary>
/// A history line of the request detail (spec 0004, R-8). Assignment lines carry the assignee's name and, for a
/// reassignment, the previous one's, as they were when it happened (spec 0010, R-6).
/// </summary>
public sealed record RequestHistoryView(
    DateTimeOffset OccurredAt,
    HistoryKind Kind,
    string ActorName,
    RequestStatus Status,
    string? AssigneeName,
    string? PreviousAssigneeName);

/// <summary>
/// A comment of the request detail (spec 0012, R-3): who wrote it (their name then), when, what kind and its text.
/// Internal notes reach only viewers with an IT role (R-4).
/// </summary>
public sealed record RequestCommentView(DateTimeOffset CreatedAt, string AuthorName, CommentKind Kind, string Body);

/// <summary>A user named on a request (spec 0010): their id and current name.</summary>
public sealed record RequestPersonView(Guid Id, string Name);

/// <summary>
/// The request detail (spec 0004, R-8; spec 0010, R-4 / R-7 / R-8). <see cref="Version"/> is what an assignment
/// sends back, so a request changed in the meantime is not overwritten; <see cref="CanAssign"/> says whether the
/// viewer may assign it now (its unit's manager, in an assignable status); <see cref="CanClaim"/> whether the viewer
/// may claim it now (staff of its unit, "Birime İletildi" and unassigned; spec 0020, R-7). <see cref="CanStartWork"/> and
/// <see cref="CanComplete"/> say whether the viewer, its assignee, may take the next step now (spec 0011, R-4).
/// <see cref="CanRelease"/> says whether the viewer, its assignee, may give it back to its unit now (spec 0023, R-7).
/// <see cref="CanComment"/> and <see cref="CanWriteInternalNote"/> say whether the viewer may write a comment or an
/// internal note now (spec 0012, R-4 / R-5). <see cref="Comments"/> and <see cref="History"/> hold no internal note,
/// nor its line, for a viewer without an IT role (R-4).
/// </summary>
public sealed record RequestDetailView(
    string Number,
    string Title,
    string Description,
    ItUnit ItUnit,
    string CategoryName,
    Priority Priority,
    RequestStatus Status,
    DateTimeOffset CreatedAt,
    RequestPersonView? Assignee,
    uint Version,
    bool CanAssign,
    bool CanClaim,
    bool CanStartWork,
    bool CanComplete,
    bool CanRelease,
    bool CanComment,
    bool CanWriteInternalNote,
    RequestHistoryView[] History,
    RequestCommentView[] Comments);

/// <summary>A row of "Birim Talepleri" (spec 0010, R-3). <see cref="AssigneeName"/> is <c>null</c> when unassigned.</summary>
public sealed record UnitRequestSummaryView(
    string Number,
    string Title,
    string CategoryName,
    string RequesterName,
    Priority Priority,
    RequestStatus Status,
    string? AssigneeName,
    DateTimeOffset CreatedAt);

/// <summary>
/// One page of "Birim Talepleri", newest first, 20 a page (spec 0010, R-3). <see cref="Unit"/> is the unit the
/// viewer manages; <c>null</c> means they manage none, and the page is empty. <see cref="HasAnyInUnit"/> says whether
/// the unit has any request at all, whatever the status, the search and the assignee (spec 0016, AC-7; spec 0017).
/// <see cref="Assignees"/> are the "Atanan" choices, worked out from the unfiltered unit (spec 0017, R-2); empty when
/// the viewer manages no unit. <see cref="Scope"/> says which view it is (spec 0018, R-3): the manager's, the staff's
/// forwarded requests — then <see cref="Unit"/> is <c>null</c> and <see cref="HasAnyInUnit"/> says whether anything
/// waits at all, whatever the search — or <c>null</c>, neither.
/// </summary>
public sealed record UnitRequestPageView(
    UnitRequestSummaryView[] Items,
    int Page,
    int PageSize,
    int TotalCount,
    ItUnit? Unit,
    bool HasAnyInUnit,
    UnitAssigneeChoiceView[] Assignees,
    UnitRequestsScope? Scope);

/// <summary>Spec 0018, R-3: the two views of "Birim Talepleri".</summary>
public enum UnitRequestsScope
{
    /// <summary>The unit the viewer manages, every request (spec 0010, 0016, 0017).</summary>
    Managed,

    /// <summary>The units the viewer works in, their forwarded and unassigned requests only (spec 0018).</summary>
    Forwarded,
}

/// <summary>
/// A person of the "Atanan" choice of "Birim Talepleri" (spec 0017, R-2): the unit's active staff
/// (<see cref="CanAssign"/>) and the people currently assigned to one of the unit's requests who are no longer its
/// active staff ("(artık atanamaz)"). The e-mail tells apart people of the same name.
/// </summary>
public sealed record UnitAssigneeChoiceView(Guid Id, string FullName, string Email, bool CanAssign);

/// <summary>A row of "Bana Atanan İşler" (spec 0011, R-1): the assignee is the viewer, so there is no assignee column.</summary>
public sealed record AssignedRequestSummaryView(
    string Number,
    string Title,
    string CategoryName,
    string RequesterName,
    Priority Priority,
    RequestStatus Status,
    DateTimeOffset CreatedAt);

/// <summary>One page of "Bana Atanan İşler", newest first, 20 a page (spec 0011, R-1).</summary>
public sealed record AssignedRequestPageView(AssignedRequestSummaryView[] Items, int Page, int PageSize, int TotalCount, bool HasAnyAssigned);
