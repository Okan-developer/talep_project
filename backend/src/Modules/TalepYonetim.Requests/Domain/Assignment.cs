namespace TalepYonetim.Requests.Domain;

/// <summary>The person a request is assigned to: an active staff member of its unit (spec 0010, R-4).</summary>
public sealed record Assignee(Guid UserId, string FullName);

/// <summary>Why <see cref="Request.Assign"/> refused (spec 0010, R-5).</summary>
public enum AssignmentRefusal
{
    /// <summary>The status is not "Birime İletildi", "Atandı" or "İşlemde" (BR-2).</summary>
    StatusNotAssignable,

    /// <summary>The request is already assigned to that person.</summary>
    SameAssignee,
}

/// <summary>Why a claim was refused (spec 0020, R-3).</summary>
public enum ClaimRefusal
{
    /// <summary>The request is assigned, or its status is not "Birime İletildi" (S1).</summary>
    NotClaimable,
}

/// <summary>Why a release was refused (spec 0023, R-3).</summary>
public enum ReleaseRefusal
{
    /// <summary>The status is not "Atandı" (S2).</summary>
    NotReleasable,
}
