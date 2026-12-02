using Shouldly;
using TalepYonetim.Identity.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0005, R-4 / R-6 / R-8 / AC-9: what an edit changes and how the audit text reads.</summary>
public sealed class UserChangeTests
{
    private static readonly Guid Accounting = Guid.Parse("019aa000-0000-7000-8000-000000000002");
    private static readonly Guid Finance = Guid.Parse("019aa000-0000-7000-8000-000000000003");

    private static readonly UserSnapshot Before = new("Ayşe Yılmaz", Accounting, "Muhasebe", [Roles.Requester]);

    [Fact]
    public void TheSameValues_AreNoChange_AndDescribeNothing()
    {
        var change = UserChange.Between(Before, Before with { Roles = [Roles.Requester] });

        change.HasChanges.ShouldBeFalse();
        change.EndsSessions.ShouldBeFalse();
        change.Describe().ShouldBeEmpty();
    }

    [Fact]
    public void TheRoleOrder_IsNoChange() =>
        UserChange.Between(
                Before with { Roles = [Roles.Requester, Roles.Admin] },
                Before with { Roles = [Roles.Admin, Roles.Requester] })
            .HasChanges.ShouldBeFalse();

    [Fact]
    public void OnlyTheChangedFields_AreDescribed_WithTurkishNames()
    {
        var change = UserChange.Between(
            Before,
            Before with { DepartmentId = Finance, DepartmentName = "Finans", Roles = [Roles.ItUnitManager, Roles.Requester] });

        change.Describe().ShouldBe(
            "Departman: Muhasebe → Finans; Roller: Talep Sahibi → Talep Sahibi, BT Birim Yöneticisi");
        change.NameChanged.ShouldBeFalse();
    }

    [Fact]
    public void ANameChange_IsDescribed_AndKeepsTheSessions()
    {
        var change = UserChange.Between(Before, Before with { FullName = "Ayşe Demir" });

        change.Describe().ShouldBe("Ad soyad: Ayşe Yılmaz → Ayşe Demir");
        change.HasChanges.ShouldBeTrue();
        change.EndsSessions.ShouldBeFalse();
    }

    [Fact]
    public void ARoleChange_EndsTheSessions() =>
        UserChange.Between(Before, Before with { Roles = [Roles.Admin] }).EndsSessions.ShouldBeTrue();

    [Fact]
    public void ADepartmentChange_EndsTheSessions() =>
        UserChange.Between(Before, Before with { DepartmentId = Finance, DepartmentName = "Finans" }).EndsSessions.ShouldBeTrue();

    [Fact]
    public void Activation_IsDescribedAsAStatusChange()
    {
        UserChange.DescribeActivation(isActiveNow: false).ShouldBe("Durum: Aktif → Pasif");
        UserChange.DescribeActivation(isActiveNow: true).ShouldBe("Durum: Pasif → Aktif");
    }
}
