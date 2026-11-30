using Shouldly;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0004, R-4 / AC-3: creating a request in a category without approval steps.</summary>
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
}
