using Shouldly;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0004, R-4 / AC-3: creating a request in a category without approval steps. Spec 0010, R-4 / R-5: assigning it.</summary>
public sealed class RequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 11, 5, 0, TimeSpan.Zero);
    private static readonly CategoryInfo Direct = new(Guid.CreateVersion7(), "Sunucu", ItUnit.System, ApprovalStepCount: 0);
    private static readonly Actor Requester = new(Guid.CreateVersion7(), "Talep Sahibi");
    private static readonly Guid Department = Guid.CreateVersion7();

    [Fact]
    public void Create_WithoutApprovalSteps_GoesStraightToTheUnit_AndRecordsItsHistory()
    {
        var request = Request.Create(new RequestNumber(2026, 7), Direct, Priority.High, "  Sunucu yanıt vermiyor  ", "  Uygulama sunucusu sabah 9'dan beri kapalı.  ", Requester, Department, Now);

        request.Status.ShouldBe(RequestStatus.ForwardedToUnit);
        request.Number.ShouldBe("TLP-2026-000007");
        request.ItUnit.ShouldBe(ItUnit.System);
        request.CategoryId.ShouldBe(Direct.Id);
        request.RequesterId.ShouldBe(Requester.UserId);
        request.RequesterDepartmentId.ShouldBe(Department);
        request.Title.ShouldBe("Sunucu yanıt vermiyor");
        request.Description.ShouldBe("Uygulama sunucusu sabah 9'dan beri kapalı.");
        request.CreatedAt.ShouldBe(Now);

        var line = request.History.ShouldHaveSingleItem();
        line.Kind.ShouldBe(HistoryKind.Created);
        line.Status.ShouldBe(RequestStatus.ForwardedToUnit);
        line.ActorUserId.ShouldBe(Requester.UserId);
        line.ActorName.ShouldBe("Talep Sahibi");
        line.OccurredAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_InACategoryWithApprovalSteps_IsNotSupportedYet() =>
        Should.Throw<NotSupportedException>(() => Request.Create(
            new RequestNumber(2026, 1), Direct with { ApprovalStepCount = 1 }, Priority.Low, "Başlık", "Yeterince uzun açıklama", Requester, Department, Now));

    private static readonly Actor SystemManager = new(Guid.CreateVersion7(), "Selin Sistem") { ManagedUnit = ItUnit.System };
    private static readonly Assignee Ayse = new(Guid.CreateVersion7(), "Ayşe Yılmaz");
    private static readonly Assignee Bora = new(Guid.CreateVersion7(), "Bora Kaya");

    [Fact]
    public void Assign_AForwardedRequest_MakesItAssigned_AndRecordsTheAssignee()
    {
        var request = NewRequest();
        var later = Now.AddHours(1);

        request.Assign(Ayse, null, SystemManager, later).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.Assigned);
        request.AssigneeId.ShouldBe(Ayse.UserId);
        var line = request.History[^1];
        line.Kind.ShouldBe(HistoryKind.Assigned);
        line.Status.ShouldBe(RequestStatus.Assigned);
        line.ActorUserId.ShouldBe(SystemManager.UserId);
        line.ActorName.ShouldBe("Selin Sistem");
        line.AssigneeName.ShouldBe("Ayşe Yılmaz");
        line.PreviousAssigneeName.ShouldBeNull();
        line.OccurredAt.ShouldBe(later);
    }

    [Fact]
    public void Assign_AnAssignedRequestToSomeoneElse_IsAReassignment_AndStaysAssigned()
    {
        var request = NewRequest();
        request.Assign(Ayse, null, SystemManager, Now).ShouldBeNull();

        request.Assign(Bora, "Ayşe Yılmaz", SystemManager, Now.AddMinutes(1)).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.Assigned);
        request.AssigneeId.ShouldBe(Bora.UserId);
        var line = request.History[^1];
        line.Kind.ShouldBe(HistoryKind.Reassigned);
        line.PreviousAssigneeName.ShouldBe("Ayşe Yılmaz");
        line.AssigneeName.ShouldBe("Bora Kaya");
    }

    [Fact]
    public void Assign_ToTheCurrentAssignee_IsRefused_AndChangesNothing()
    {
        var request = NewRequest();
        request.Assign(Ayse, null, SystemManager, Now).ShouldBeNull();

        request.Assign(Ayse, "Ayşe Yılmaz", SystemManager, Now).ShouldBe(AssignmentRefusal.SameAssignee);

        request.History.Count.ShouldBe(2);
    }

    [Fact]
    public void Assign_ByAnyoneButTheUnitsManager_Throws()
    {
        var softwareManager = new Actor(Guid.CreateVersion7(), "Mert") { ManagedUnit = ItUnit.Software };

        Should.Throw<InvalidOperationException>(() => NewRequest().Assign(Ayse, null, softwareManager, Now));
        Should.Throw<InvalidOperationException>(() => NewRequest().Assign(Ayse, null, Requester, Now));
    }

    [Fact]
    public void AcceptsAssignment_OnlyForwardedAssignedAndInProgress() =>
        Enum.GetValues<RequestStatus>().Where(AcceptsIn).ShouldBe(
            [RequestStatus.ForwardedToUnit, RequestStatus.Assigned, RequestStatus.InProgress]);

    private static bool AcceptsIn(RequestStatus status)
    {
        var request = NewRequest();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, status);
        return request.AcceptsAssignment;
    }

    // spec 0020: a staff member claims a forwarded request (R-1…R-3, BR-11)
    private static readonly Actor SystemStaffAyse = new(Ayse.UserId, Ayse.FullName) { StaffUnits = [ItUnit.System] };

    [Fact]
    public void Claim_AForwardedUnassignedRequest_AssignsTheClaimer_AndRecordsAnAssignment()
    {
        var request = NewRequest();
        request.AcceptsClaim.ShouldBeTrue();
        var later = Now.AddMinutes(3);

        request.Claim(Ayse, SystemStaffAyse, later).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.Assigned);
        request.AssigneeId.ShouldBe(Ayse.UserId);
        request.AcceptsClaim.ShouldBeFalse();
        var line = request.History[^1];
        line.Kind.ShouldBe(HistoryKind.Assigned);
        line.Status.ShouldBe(RequestStatus.Assigned);
        line.OccurredAt.ShouldBe(later);
        line.ActorUserId.ShouldBe(Ayse.UserId);
        line.ActorName.ShouldBe("Ayşe Yılmaz");
        line.AssigneeName.ShouldBe("Ayşe Yılmaz");
        line.PreviousAssigneeName.ShouldBeNull();
    }

    [Theory]
    [InlineData(RequestStatus.PendingApproval)]
    [InlineData(RequestStatus.Assigned)]
    [InlineData(RequestStatus.InProgress)]
    [InlineData(RequestStatus.AwaitingInformation)]
    [InlineData(RequestStatus.Completed)]
    [InlineData(RequestStatus.Closed)]
    [InlineData(RequestStatus.Rejected)]
    [InlineData(RequestStatus.Cancelled)]
    public void Claim_AnAssignedOrNotForwardedRequest_IsRefused_AndChangesNothing(RequestStatus status)
    {
        var request = NewRequest();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, status);
        request.AcceptsClaim.ShouldBeFalse();

        request.Claim(Ayse, SystemStaffAyse, Now).ShouldBe(ClaimRefusal.NotClaimable);

        request.Status.ShouldBe(status);
        request.AssigneeId.ShouldBeNull();
        request.History.Count.ShouldBe(1);

        // forwarded, but already assigned to someone else
        var taken = NewRequest();
        taken.Assign(Bora, null, SystemManager, Now).ShouldBeNull();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(taken, RequestStatus.ForwardedToUnit);
        taken.AcceptsClaim.ShouldBeFalse();
        taken.Claim(Ayse, SystemStaffAyse, Now).ShouldBe(ClaimRefusal.NotClaimable);
        taken.AssigneeId.ShouldBe(Bora.UserId);
    }

    [Fact]
    public void Claim_ByAnyoneButStaffOfTheUnit_OrForSomeoneElse_Throws()
    {
        var softwareStaff = new Actor(Ayse.UserId, Ayse.FullName) { StaffUnits = [ItUnit.Software] };

        Should.Throw<InvalidOperationException>(() => NewRequest().Claim(Ayse, softwareStaff, Now));
        Should.Throw<InvalidOperationException>(() => NewRequest().Claim(Ayse, SystemManager with { UserId = Ayse.UserId }, Now));
        Should.Throw<InvalidOperationException>(() => NewRequest().Claim(Bora, SystemStaffAyse, Now));
    }

    // spec 0011: the assignee's work (R-2…R-4, BR-2, BR-12)
    private static readonly Actor AyseAtWork = new(Ayse.UserId, Ayse.FullName) { StaffUnits = [ItUnit.System] };

    [Fact]
    public void ChangeWorkStatus_AssignedToInProgress_ThenCompleted_RecordsEachStep()
    {
        var request = AssignedToAyse();
        var started = Now.AddHours(1);

        request.ChangeWorkStatus(RequestStatus.InProgress, AyseAtWork, started).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.InProgress);
        var line = request.History[^1];
        line.Kind.ShouldBe(HistoryKind.Started);
        line.Status.ShouldBe(RequestStatus.InProgress);
        line.ActorUserId.ShouldBe(Ayse.UserId);
        line.ActorName.ShouldBe("Ayşe Yılmaz");
        line.OccurredAt.ShouldBe(started);

        request.ChangeWorkStatus(RequestStatus.Completed, AyseAtWork, started.AddHours(2)).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.Completed);
        request.History[^1].Kind.ShouldBe(HistoryKind.Completed);
        request.History[^1].Status.ShouldBe(RequestStatus.Completed);
        request.AssigneeId.ShouldBe(Ayse.UserId);
    }

    [Theory]
    [InlineData(RequestStatus.Assigned, RequestStatus.Completed)]
    [InlineData(RequestStatus.Assigned, RequestStatus.Assigned)]
    [InlineData(RequestStatus.InProgress, RequestStatus.InProgress)]
    [InlineData(RequestStatus.InProgress, RequestStatus.Assigned)]
    [InlineData(RequestStatus.Completed, RequestStatus.InProgress)]
    [InlineData(RequestStatus.Completed, RequestStatus.Completed)]
    [InlineData(RequestStatus.ForwardedToUnit, RequestStatus.InProgress)]
    [InlineData(RequestStatus.Closed, RequestStatus.Completed)]
    [InlineData(RequestStatus.Rejected, RequestStatus.InProgress)]
    [InlineData(RequestStatus.Cancelled, RequestStatus.Completed)]
    [InlineData(RequestStatus.AwaitingInformation, RequestStatus.InProgress)]
    [InlineData(RequestStatus.PendingApproval, RequestStatus.InProgress)]
    public void ChangeWorkStatus_AnyOtherMove_IsRefused_AndChangesNothing(RequestStatus from, RequestStatus target)
    {
        var request = AssignedToAyse();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, from);
        var lines = request.History.Count;

        request.ChangeWorkStatus(target, AyseAtWork, Now).ShouldBe(WorkStatusRefusal.TransitionNotAllowed);

        request.Status.ShouldBe(from);
        request.History.Count.ShouldBe(lines);
    }

    [Fact]
    public void ChangeWorkStatus_ByAnyoneButTheAssignee_StillStaffOfTheUnit_Throws()
    {
        var request = AssignedToAyse();
        var bora = new Actor(Bora.UserId, Bora.FullName) { StaffUnits = [ItUnit.System] };
        var ayseNoLongerStaff = new Actor(Ayse.UserId, Ayse.FullName);
        var ayseInTheOtherUnit = new Actor(Ayse.UserId, Ayse.FullName) { StaffUnits = [ItUnit.Software] };

        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.InProgress, bora, Now));
        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.InProgress, SystemManager, Now));
        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.InProgress, Requester, Now));
        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.InProgress, ayseNoLongerStaff, Now));
        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.InProgress, ayseInTheOtherUnit, Now));
        request.Status.ShouldBe(RequestStatus.Assigned);
    }

    [Fact]
    public void NextWorkStatus_OnlyFromAssignedAndInProgress() =>
        Enum.GetValues<RequestStatus>().Where(s => NextIn(s) is not null).ShouldBe(
            [RequestStatus.Assigned, RequestStatus.InProgress]);

    private static RequestStatus? NextIn(RequestStatus status)
    {
        var request = NewRequest();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, status);
        return request.NextWorkStatus;
    }

    // spec 0023: the assignee releases an "Atandı" request (R-1…R-3, R-5; BR-2, BR-12)
    [Fact]
    public void Release_AnAssignedRequest_ReturnsItToTheUnit_AndRecordsTheRelease()
    {
        var request = AssignedToAyse();
        var released = Now.AddHours(1);
        request.AcceptsRelease.ShouldBeTrue();

        request.Release(AyseAtWork, released).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.ForwardedToUnit);
        request.AssigneeId.ShouldBeNull();
        request.AcceptsRelease.ShouldBeFalse();
        request.AcceptsClaim.ShouldBeTrue(); // the unit's staff may claim it again (R-2)
        var line = request.History[^1];
        line.Kind.ShouldBe(HistoryKind.Released);
        line.Status.ShouldBe(RequestStatus.ForwardedToUnit);
        line.ActorUserId.ShouldBe(Ayse.UserId);
        line.ActorName.ShouldBe("Ayşe Yılmaz");
        line.OccurredAt.ShouldBe(released);
    }

    [Theory]
    [InlineData(RequestStatus.InProgress)]
    [InlineData(RequestStatus.ForwardedToUnit)]
    [InlineData(RequestStatus.Completed)]
    [InlineData(RequestStatus.Closed)]
    [InlineData(RequestStatus.Cancelled)]
    [InlineData(RequestStatus.Rejected)]
    [InlineData(RequestStatus.AwaitingInformation)]
    [InlineData(RequestStatus.PendingApproval)]
    public void Release_InAnyOtherStatus_IsRefused_AndChangesNothing(RequestStatus status)
    {
        var request = AssignedToAyse();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, status);
        var lines = request.History.Count;
        request.AcceptsRelease.ShouldBeFalse();

        request.Release(AyseAtWork, Now).ShouldBe(ReleaseRefusal.NotReleasable);

        request.Status.ShouldBe(status);
        request.AssigneeId.ShouldBe(Ayse.UserId);
        request.History.Count.ShouldBe(lines);
    }

    [Fact]
    public void Release_ByAnyoneButTheAssignee_StillStaffOfTheUnit_Throws()
    {
        var request = AssignedToAyse();
        var bora = new Actor(Bora.UserId, Bora.FullName) { StaffUnits = [ItUnit.System] };
        var ayseNoLongerStaff = new Actor(Ayse.UserId, Ayse.FullName);
        var ayseInTheOtherUnit = new Actor(Ayse.UserId, Ayse.FullName) { StaffUnits = [ItUnit.Software] };

        Should.Throw<InvalidOperationException>(() => request.Release(bora, Now));
        Should.Throw<InvalidOperationException>(() => request.Release(SystemManager, Now));
        Should.Throw<InvalidOperationException>(() => request.Release(Requester, Now));
        Should.Throw<InvalidOperationException>(() => request.Release(ayseNoLongerStaff, Now));
        Should.Throw<InvalidOperationException>(() => request.Release(ayseInTheOtherUnit, Now));
        request.Status.ShouldBe(RequestStatus.Assigned);
        request.AssigneeId.ShouldBe(Ayse.UserId);
    }

    // spec 0012: comments, internal notes and the resolution note (R-1…R-8)
    private static readonly Actor ItManager = SystemManager with { HoldsItRole = true };

    [Fact]
    public void AddComment_IsWrittenTrimmed_WithItsLine_AndLeavesTheRequestAsItWas()
    {
        var request = AssignedToAyse();
        var status = request.Status;
        var written = Now.AddHours(1);

        request.AddComment("  Yazıcı hâlâ çalışmıyor.\nKağıt sıkışıyor.  ", false, Requester, written).ShouldBeNull();

        var comment = request.Comments.ShouldHaveSingleItem();
        comment.Kind.ShouldBe(CommentKind.Comment);
        comment.Body.ShouldBe("Yazıcı hâlâ çalışmıyor.\nKağıt sıkışıyor.");
        comment.AuthorUserId.ShouldBe(Requester.UserId);
        comment.AuthorName.ShouldBe("Talep Sahibi");
        comment.CreatedAt.ShouldBe(written);
        var line = request.History[^1];
        line.Kind.ShouldBe(HistoryKind.CommentAdded);
        line.Status.ShouldBe(status);
        line.ActorName.ShouldBe("Talep Sahibi");
        line.OccurredAt.ShouldBe(written);
        request.Status.ShouldBe(status);
    }

    [Fact]
    public void AddComment_AsAnInternalNote_NeedsAnItRole()
    {
        var request = AssignedToAyse();
        var lines = request.History.Count;

        request.AddComment("Dış servis yanıtı bekleniyor.", true, Requester, Now).ShouldBe(CommentRefusal.InternalNoteNotAllowed);
        request.AddComment("Dış servis yanıtı bekleniyor.", true, SystemManager, Now).ShouldBe(CommentRefusal.InternalNoteNotAllowed);
        request.Comments.ShouldBeEmpty();
        request.History.Count.ShouldBe(lines);

        request.AddComment("Dış servis yanıtı bekleniyor.", true, ItManager, Now).ShouldBeNull();
        request.Comments.ShouldHaveSingleItem().Kind.ShouldBe(CommentKind.InternalNote);
        request.History[^1].Kind.ShouldBe(HistoryKind.InternalNoteAdded);
    }

    [Fact]
    public void AcceptsComments_InEveryStatusButClosedRejectedAndCancelled() =>
        Enum.GetValues<RequestStatus>().Where(s => !CommentsIn(s)).ShouldBe(
            [RequestStatus.Closed, RequestStatus.Rejected, RequestStatus.Cancelled]);

    private static bool CommentsIn(RequestStatus status)
    {
        var request = NewRequest();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, status);
        return request.AcceptsComments;
    }

    [Theory]
    [InlineData(RequestStatus.Closed)]
    [InlineData(RequestStatus.Rejected)]
    [InlineData(RequestStatus.Cancelled)]
    public void AddComment_ToAClosedRequest_IsRefused_AndChangesNothing(RequestStatus status)
    {
        var request = NewRequest();
        typeof(Request).GetProperty(nameof(Request.Status))!.SetValue(request, status);
        var lines = request.History.Count;

        request.AddComment("Sorun devam ediyor.", false, Requester, Now).ShouldBe(CommentRefusal.StatusClosed);
        request.AddComment("Not.", true, ItManager, Now).ShouldBe(CommentRefusal.StatusClosed);

        request.Comments.ShouldBeEmpty();
        request.History.Count.ShouldBe(lines);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a\u0000b")]
    public void AddComment_WithTextTheCallerShouldHaveRefused_Throws(string body) =>
        Should.Throw<ArgumentException>(() => NewRequest().AddComment(body, false, Requester, Now));

    [Fact]
    public void Completing_WithAResolutionNote_WritesTheNote_AfterTheCompletedLine()
    {
        var request = AssignedToAyse();
        request.ChangeWorkStatus(RequestStatus.InProgress, AyseAtWork, Now).ShouldBeNull();
        var done = Now.AddHours(2);

        request.ChangeWorkStatus(RequestStatus.Completed, AyseAtWork, done, "  Toner değiştirildi.  ").ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.Completed);
        var note = request.Comments.ShouldHaveSingleItem();
        note.Kind.ShouldBe(CommentKind.ResolutionNote);
        note.Body.ShouldBe("Toner değiştirildi.");
        note.AuthorName.ShouldBe("Ayşe Yılmaz");
        request.History[^2].Kind.ShouldBe(HistoryKind.Completed);
        request.History[^1].Kind.ShouldBe(HistoryKind.CommentAdded);
        request.History[^1].Status.ShouldBe(RequestStatus.Completed);
        request.History[^1].OccurredAt.ShouldBeGreaterThan(request.History[^2].OccurredAt);
        request.History[^1].OccurredAt.ShouldBeLessThan(done.AddSeconds(1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    public void Completing_WithABlankResolutionNote_WritesNoComment(string? note)
    {
        var request = AssignedToAyse();
        request.ChangeWorkStatus(RequestStatus.InProgress, AyseAtWork, Now).ShouldBeNull();

        request.ChangeWorkStatus(RequestStatus.Completed, AyseAtWork, Now, note).ShouldBeNull();

        request.Status.ShouldBe(RequestStatus.Completed);
        request.Comments.ShouldBeEmpty();
        request.History[^1].Kind.ShouldBe(HistoryKind.Completed);
    }

    [Fact]
    public void AResolutionNote_WhenStartingTheWork_OrTooLong_Throws()
    {
        var request = AssignedToAyse();
        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.InProgress, AyseAtWork, Now, "Not"));
        request.Status.ShouldBe(RequestStatus.Assigned);

        request.ChangeWorkStatus(RequestStatus.InProgress, AyseAtWork, Now).ShouldBeNull();
        Should.Throw<InvalidOperationException>(() => request.ChangeWorkStatus(RequestStatus.Completed, AyseAtWork, Now, new string('a', 2001)));
        request.Status.ShouldBe(RequestStatus.InProgress);
        request.Comments.ShouldBeEmpty();
    }

    private static Request AssignedToAyse()
    {
        var request = NewRequest();
        request.Assign(Ayse, null, SystemManager, Now).ShouldBeNull();
        return request;
    }

    private static Request NewRequest() =>
        Request.Create(new RequestNumber(2026, 1), Direct, Priority.Low, "Başlık", "Yeterince uzun açıklama", Requester, Department, Now);
}
