using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Web.Components.Layout;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Web.Tests;

/// <summary>Sino de notificações (#165): contador, cor pela mais grave, lista, abertura e leitura em lote.</summary>
public sealed class NotificationBellTests : IAsyncDisposable
{
    private static readonly DateOnly s_today = DateOnly.FromDateTime(DateTime.Today);

    private readonly FakeNotifications _notifications = new();
    private readonly BunitContext _context;

    public NotificationBellTests()
    {
        _context = new BunitContext();
        _context.Services.AddSingleton<INotifications>(_notifications);
        _context.UseAppUi().UseDefaultPreferences();
    }

    [Fact]
    public void ThreeUnreadShowTheCounter()
    {
        _notifications.Add(NotificationSeverity.Info, s_today, "A").Add(NotificationSeverity.Info, s_today, "B").Add(NotificationSeverity.Warning, s_today, "C");

        var layout = RenderLayout();

        Assert.Equal("3", layout.Find("[data-notification-count]").TextContent);
        Assert.Equal("Notificações: 3 não lidas", layout.Find("[data-notification-button]").GetAttribute("aria-label"));
    }

    [Fact]
    public void ACriticalUnreadPaintsTheCounterRed()
    {
        _notifications.Add(NotificationSeverity.Critical, s_today, "Vencida").Add(NotificationSeverity.Info, s_today, "Dica").Add(NotificationSeverity.Info, s_today, "Outra");

        var count = RenderLayout().Find("[data-notification-count]");

        Assert.Contains("level-critical", count.ClassList);
    }

    [Fact]
    public void OnlyTipsUnreadPaintTheCounterBlue()
    {
        _notifications.Add(NotificationSeverity.Info, s_today, "Dica").Add(NotificationSeverity.Critical, s_today, "Lida", isRead: true);

        var count = RenderLayout().Find("[data-notification-count]");

        Assert.Contains("level-info", count.ClassList);
    }

    [Fact]
    public void WithoutUnreadThereIsNoCounter()
    {
        _notifications.Add(NotificationSeverity.Info, s_today, "Lida", isRead: true);

        var layout = RenderLayout();

        Assert.Empty(layout.FindAll("[data-notification-count]"));
        Assert.Equal("Notificações", layout.Find("[data-notification-button]").GetAttribute("aria-label"));
    }

    [Fact]
    public void TheBellIsInTheSidebarOnTheDesktopAndInTheTopBarOnThePhone()
    {
        Assert.Single(RenderLayout(isMobile: false).FindAll(".sidebar [data-notification-bell]"));
    }

    [Fact]
    public void OnThePhoneTheBellIsInTheTopBar()
    {
        var layout = RenderLayout(isMobile: true);

        Assert.Single(layout.FindAll(".topbar [data-notification-bell]"));
        Assert.Single(layout.FindAll("[data-notification-bell]"));
    }

    [Fact]
    public void TheListShowsTheNewestFirstWithTheUnreadHighlighted()
    {
        _notifications.Add(NotificationSeverity.Info, s_today.AddDays(-10), "Antiga", isRead: true).Add(NotificationSeverity.Warning, s_today.AddDays(-2), "Recente");

        var layout = OpenMenu();

        var items = layout.FindAll("[data-notification-item]");
        Assert.Equal(2, items.Count);
        Assert.Contains("Recente", items[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("is-unread", items[0].ClassList);
        Assert.DoesNotContain("is-unread", items[1].ClassList);
        Assert.Contains("Alerta", items[0].TextContent, StringComparison.Ordinal);
        Assert.Contains(s_today.AddDays(-2).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture), items[0].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutNotificationsTheListSaysSo()
    {
        var layout = OpenMenu();

        Assert.Equal("Nenhuma notificação", layout.Find("[data-notification-empty]").TextContent);
    }

    [Fact]
    public void ACriticalNotificationIsHighlightedInTheListWithItsLabel()
    {
        _notifications.Add(NotificationSeverity.Critical, s_today, "Vencida");

        var item = OpenMenu().Find("[data-notification-item]");

        Assert.Contains("level-critical", item.ClassList);
        Assert.Contains("Crítico", item.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void OpeningAnUnreadNotificationShowsItsContentMarksItReadAndLowersTheCounter()
    {
        var content = new NotificationContent(
            null,
            [new NotificationMessage(NotificationSeverity.Info, [NotificationTextPart.Of("Gaste até "), NotificationTextPart.Of(new Money(250m)), NotificationTextPart.Of(" por dia.")])],
            [new NotificationGroup("Vencidas", NotificationSeverity.Critical, new Money(1200m), [new NotificationGroupItem("Luz", s_today, new Money(1200m), "Conta Corrente")])],
            new NotificationLink("/pendentes", "Ver pendências"));
        _notifications.Add(NotificationSeverity.Critical, s_today, "1 vencida", content).Add(NotificationSeverity.Info, s_today, "Outra");
        var layout = OpenMenu();

        layout.FindAll("[data-notification-item]")[0].Click();

        layout.WaitForAssertion(() => Assert.Single(layout.FindAll("[data-notification-detail]")));
        var detail = layout.Find("[data-notification-detail]");
        Assert.Contains("level-critical", detail.ClassList);
        Assert.Contains("Crítico", layout.Find("[data-notification-level]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Gaste até R$ 250,00 por dia.", layout.Find("[data-notification-messages]").TextContent.Replace(' ', ' '), StringComparison.Ordinal);
        Assert.Contains("R$ 1.200,00", layout.Find("[data-group-total]").TextContent.Replace(' ', ' '), StringComparison.Ordinal);
        Assert.Contains("Conta Corrente", layout.Find("[data-notification-group-item]").TextContent, StringComparison.Ordinal);
        Assert.Equal("/pendentes", layout.Find("[data-notification-link]").GetAttribute("href"));
        layout.WaitForAssertion(() => Assert.Equal("1", layout.Find("[data-notification-count]").TextContent));
    }

    [Fact]
    public void ClosingTheContentKeepsTheNotificationRead()
    {
        _notifications.Add(NotificationSeverity.Warning, s_today, "Alerta");
        var layout = OpenMenu();
        layout.Find("[data-notification-item]").Click();
        layout.WaitForAssertion(() => Assert.Single(layout.FindAll("[data-notification-close]")));

        layout.Find("[data-notification-close]").Click();

        layout.WaitForAssertion(() => Assert.Empty(layout.FindAll("[data-notification-detail]")));
        Assert.Empty(layout.FindAll("[data-notification-count]"));
    }

    [Fact]
    public void MarkingAllAsReadClearsTheCounter()
    {
        _notifications.Add(NotificationSeverity.Critical, s_today, "A").Add(NotificationSeverity.Info, s_today, "B");
        var layout = OpenMenu();

        layout.Find("[data-mark-all-read]").Click();

        layout.WaitForAssertion(() => Assert.Empty(layout.FindAll("[data-notification-count]")));
        Assert.All(layout.FindAll("[data-notification-item]"), item => Assert.Equal("true", item.GetAttribute("data-read")));
    }

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    private IRenderedComponent<MainLayout> OpenMenu()
    {
        var layout = RenderLayout();
        layout.Find("[data-notification-button]").Click();
        layout.WaitForAssertion(() => Assert.Single(layout.FindAll("[data-notification-menu]")));
        return layout;
    }

    private IRenderedComponent<MainLayout> RenderLayout(bool isMobile = false)
    {
        _context.JSInterop.Setup<bool>("agsViewport.watch", _ => true).SetResult(isMobile);
        return _context.Render<MainLayout>(parameters => parameters
            .Add(layout => layout.Body, (RenderFragment)(builder => builder.AddContent(0, "conteúdo"))));
    }
}
