using Shouldly;
using TalepYonetim.Notifications.Domain;

namespace TalepYonetim.UnitTests;

/// <summary>Spec 0015, R-1 / R-8: a notification starts unread; marking it read is one way (AC-9).</summary>
public sealed class NotificationTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void New_IsUnread()
    {
        var notification = Create();

        notification.IsRead.ShouldBeFalse();
        notification.ReadAt.ShouldBeNull();
    }

    [Fact]
    public void MarkRead_SetsTheReadTime()
    {
        var notification = Create();

        notification.MarkRead(At.AddMinutes(5));

        notification.IsRead.ShouldBeTrue();
        notification.ReadAt.ShouldBe(At.AddMinutes(5));
    }

    [Fact]
    public void MarkRead_Again_KeepsTheFirstReadTime()
    {
        var notification = Create();
        notification.MarkRead(At.AddMinutes(5));

        notification.MarkRead(At.AddMinutes(9));

        notification.ReadAt.ShouldBe(At.AddMinutes(5));
    }

    private static Notification Create() =>
        new(Guid.NewGuid(), Guid.NewGuid(), NotificationKind.AssignedToYou, Guid.NewGuid(), "TLP-2026-000001", "Yazıcı arızası", "Ayşe Yılmaz", At);
}
