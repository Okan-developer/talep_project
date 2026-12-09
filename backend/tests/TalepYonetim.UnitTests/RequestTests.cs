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

    private static Request NewRequest() =>
        Request.Create(new RequestNumber(2026, 1), Direct, Priority.Low, "Başlık", "Yeterince uzun açıklama", Requester, Department, Now);
}
