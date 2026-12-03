using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Modules.Notifications.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddNotificationsModuleReturnsTheSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddNotificationsModule("Data Source=:memory:");

        Assert.Same(services, result);
    }
}
