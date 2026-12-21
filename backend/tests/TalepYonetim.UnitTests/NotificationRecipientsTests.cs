using Shouldly;
using TalepYonetim.Notifications.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>
/// Spec 0015, R-2: who is notified of a request event, and with what (AC-1, AC-2, AC-3). Spec 0019, R-1…R-3: a request
/// forwarded to its unit also notifies the unit's staff (AC-1…AC-3).
/// </summary>
public sealed class NotificationRecipientsTests
{
    private static readonly Guid Manager = Guid.NewGuid();
    private static readonly Guid OtherManager = Guid.NewGuid();
    private static readonly Guid Requester = Guid.NewGuid();
    private static readonly Guid Assignee = Guid.NewGuid();
    private static readonly Guid PreviousAssignee = Guid.NewGuid();
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly Guid OtherStaff = Guid.NewGuid();

    [Fact]
    public void Created_ForwardedToUnit_NotifiesTheUnitManagers()
    {
        var recipients = NotificationRecipients.ForCreated("forwardedToUnit", [Manager, OtherManager], [], Requester);

        recipients.ShouldBe([new Recipient(Manager, NotificationKind.NewRequestInUnit), new Recipient(OtherManager, NotificationKind.NewRequestInUnit)]);
    }

    [Fact]
    public void Created_ByAManagerOfTheUnit_LeavesThatManagerOut()
    {
        var recipients = NotificationRecipients.ForCreated("forwardedToUnit", [Manager, OtherManager], [], Manager);

        recipients.ShouldBe([new Recipient(OtherManager, NotificationKind.NewRequestInUnit)]);
    }

    [Fact]
    public void Created_AwaitingApproval_NotifiesNobody()
    {
        NotificationRecipients.ForCreated("pendingApproval", [Manager], [], Requester).ShouldBeEmpty();
    }

    [Fact]
    public void Created_ForwardedToUnit_AlsoNotifiesTheUnitStaff()
    {
        var recipients = NotificationRecipients.ForCreated("forwardedToUnit", [Manager], [Staff, OtherStaff], Requester);

        recipients.ShouldBe([
            new Recipient(Manager, NotificationKind.NewRequestInUnit),
            new Recipient(Staff, NotificationKind.NewRequestInUnit),
            new Recipient(OtherStaff, NotificationKind.NewRequestInUnit),
        ]);
    }

    [Fact]
    public void Created_ByUnitStaff_LeavesThatStaffOut()
    {
        var recipients = NotificationRecipients.ForCreated("forwardedToUnit", [Manager], [Staff, OtherStaff], Staff);

        recipients.ShouldBe([new Recipient(Manager, NotificationKind.NewRequestInUnit), new Recipient(OtherStaff, NotificationKind.NewRequestInUnit)]);
    }

    [Fact]
    public void Created_ManagerWhoIsAlsoStaff_GetsOneNotification()
    {
        var recipients = NotificationRecipients.ForCreated("forwardedToUnit", [Manager], [Manager, Staff], Requester);

        recipients.ShouldBe([new Recipient(Manager, NotificationKind.NewRequestInUnit), new Recipient(Staff, NotificationKind.NewRequestInUnit)]);
    }

    [Fact]
    public void Created_AwaitingApproval_NotifiesNoStaff()
    {
        NotificationRecipients.ForCreated("pendingApproval", [Manager], [Staff, OtherStaff], Requester).ShouldBeEmpty();
    }

    [Fact]
    public void Assigned_NotifiesTheAssigneeThenTheRequester_NotTheAssigningManager()
    {
        var recipients = NotificationRecipients.ForAssigned(Assignee, Requester, null, Manager);

        recipients.ShouldBe([new Recipient(Assignee, NotificationKind.AssignedToYou), new Recipient(Requester, NotificationKind.YourRequestAssigned)]);
    }

    [Fact]
    public void Reassigned_AlsoNotifiesThePreviousAssignee()
    {
        var recipients = NotificationRecipients.ForAssigned(Assignee, Requester, PreviousAssignee, Manager);

        recipients.ShouldBe(
        [
            new Recipient(Assignee, NotificationKind.AssignedToYou),
            new Recipient(Requester, NotificationKind.YourRequestAssigned),
            new Recipient(PreviousAssignee, NotificationKind.ReassignedAway),
        ]);
    }

    [Fact]
    public void Assigned_OwnRequestToOneself_GivesOneNotification_TheFirstRowsText()
    {
        // G1: the staff member who is both assignee and requester gets "Size talep atandı" only
        var recipients = NotificationRecipients.ForAssigned(Assignee, Assignee, null, Manager);

        recipients.ShouldBe([new Recipient(Assignee, NotificationKind.AssignedToYou)]);
    }

    [Fact]
    public void Reassigned_AwayFromTheRequester_GivesTheRequesterOneNotification()
    {
        var recipients = NotificationRecipients.ForAssigned(Assignee, Requester, Requester, Manager);

        recipients.ShouldBe([new Recipient(Assignee, NotificationKind.AssignedToYou), new Recipient(Requester, NotificationKind.YourRequestAssigned)]);
    }

    [Fact]
    public void Assigned_ByTheRequesterManagerToSomeoneElse_LeavesTheActorOut()
    {
        var recipients = NotificationRecipients.ForAssigned(Assignee, Manager, null, Manager);

        recipients.ShouldBe([new Recipient(Assignee, NotificationKind.AssignedToYou)]);
    }

    [Theory]
    [InlineData("inProgress", NotificationKind.YourRequestInProgress)]
    [InlineData("completed", NotificationKind.YourRequestCompleted)]
    public void StatusChanged_NotifiesTheRequester(string status, NotificationKind kind)
    {
        NotificationRecipients.ForStatusChanged(status, Requester, Assignee).ShouldBe([new Recipient(Requester, kind)]);
    }

    [Theory]
    [InlineData("inProgress")]
    [InlineData("completed")]
    public void StatusChanged_OnTheAssigneesOwnRequest_NotifiesNobody(string status)
    {
        NotificationRecipients.ForStatusChanged(status, Assignee, Assignee).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("assigned")]
    [InlineData("awaitingInformation")]
    [InlineData("InProgress")]
    public void StatusChanged_ToAnyOtherStatus_NotifiesNobody(string status)
    {
        NotificationRecipients.ForStatusChanged(status, Requester, Assignee).ShouldBeEmpty();
    }
}
