using Ags.Finance.Modules.Notifications.Domain;

namespace Ags.Finance.Modules.Notifications.Tests;

public sealed class NotificationTests
{
    private static readonly DateOnly s_today = new(2026, 12, 3);

    [Fact]
    public void ANewNotificationIsUnread()
    {
        var notification = Notification.Create(NotificationKind.DueItems, NotificationSeverity.Warning, s_today, "  Título  ", "{}");

        Assert.False(notification.IsRead);
        Assert.Equal("Título", notification.Title);
    }

    [Fact]
    public void MarkingAsReadKeepsTheFirstReadingTime()
    {
        var notification = Notification.Create(NotificationKind.DueItems, NotificationSeverity.Warning, s_today, "Título", "{}");
        var first = new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

        Assert.True(notification.MarkAsRead(first));
        Assert.False(notification.MarkAsRead(first.AddHours(1)));

        Assert.Equal(first, notification.ReadAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TitleIsRequired(string title)
    {
        Assert.ThrowsAny<ArgumentException>(() => Notification.Create(NotificationKind.DueItems, NotificationSeverity.Info, s_today, title, "{}"));
    }

    [Fact]
    public void TitleHasAMaximumLength()
    {
        Assert.Throws<ArgumentException>(() => Notification.Create(NotificationKind.DueItems, NotificationSeverity.Info, s_today, new string('a', 201), "{}"));
    }

    [Fact]
    public void UnknownSeverityIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Notification.Create(NotificationKind.DueItems, (NotificationSeverity)99, s_today, "Título", "{}"));
    }
}
