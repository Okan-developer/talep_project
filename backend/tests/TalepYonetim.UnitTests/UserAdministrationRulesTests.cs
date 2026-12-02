using Shouldly;
using TalepYonetim.Identity.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0005, R-7 / AC-8: the lock-out guard of user administration.</summary>
public sealed class UserAdministrationRulesTests
{
    private static readonly Guid Actor = Guid.Parse("019ae000-0000-7000-8000-000000000001");
    private static readonly Guid Other = Guid.Parse("019ae000-0000-7000-8000-000000000002");

    [Fact]
    public void AnAdmin_CannotDeactivateThemselves_EvenWithOtherAdmins() =>
        UserAdministrationRules.CheckDeactivation(Actor, Actor, targetIsAdmin: true, activeAdminCount: 3)
            .ShouldBe(AdminGuardViolation.DeactivateSelf);

    [Fact]
    public void TheLastActiveAdmin_CannotBeDeactivated() =>
        UserAdministrationRules.CheckDeactivation(Actor, Other, targetIsAdmin: true, activeAdminCount: 1)
            .ShouldBe(AdminGuardViolation.LastActiveAdmin);

    [Fact]
    public void AnotherAdmin_CanBeDeactivated_WhileOneStays() =>
        UserAdministrationRules.CheckDeactivation(Actor, Other, targetIsAdmin: true, activeAdminCount: 2).ShouldBeNull();

    [Fact]
    public void ANonAdmin_CanBeDeactivated() =>
        UserAdministrationRules.CheckDeactivation(Actor, Other, targetIsAdmin: false, activeAdminCount: 1).ShouldBeNull();

    [Fact]
    public void AnAdmin_CannotRemoveTheirOwnAdminRole_EvenWithOtherAdmins() =>
        UserAdministrationRules.CheckRoleChange(Actor, Actor, true, [Roles.Admin, Roles.Requester], [Roles.Requester], 3)
            .ShouldBe(AdminGuardViolation.RemoveOwnAdminRole);

    [Fact]
    public void AnAdmin_CanChangeTheirOtherRoles() =>
        UserAdministrationRules.CheckRoleChange(Actor, Actor, true, [Roles.Admin], [Roles.Admin, Roles.ItUnitManager], 1).ShouldBeNull();

    [Fact]
    public void TheLastActiveAdmin_CannotLoseTheAdminRole() =>
        UserAdministrationRules.CheckRoleChange(Actor, Other, true, [Roles.Admin], [Roles.Requester], 1)
            .ShouldBe(AdminGuardViolation.LastActiveAdmin);

    [Fact]
    public void AnAdmin_CanLoseTheAdminRole_WhileAnotherStays() =>
        UserAdministrationRules.CheckRoleChange(Actor, Other, true, [Roles.Admin], [Roles.Requester], 2).ShouldBeNull();

    [Fact]
    public void AnInactiveAdmin_CanLoseTheAdminRole_ItCountsForNothing() =>
        UserAdministrationRules.CheckRoleChange(Actor, Other, false, [Roles.Admin], [Roles.Requester], 1).ShouldBeNull();

    [Fact]
    public void GivingTheAdminRole_IsNeverRefused() =>
        UserAdministrationRules.CheckRoleChange(Actor, Other, true, [Roles.Requester], [Roles.Admin], 1).ShouldBeNull();
}
