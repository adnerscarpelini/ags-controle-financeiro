using Ags.Finance.Modules.Notifications.Application.Content;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using DomainSeverity = Ags.Finance.Modules.Notifications.Domain.NotificationSeverity;
using PublicKind = Ags.Finance.Modules.Notifications.Contracts.NotificationKind;
using PublicSeverity = Ags.Finance.Modules.Notifications.Contracts.NotificationSeverity;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Os tipos públicos espelham os do domínio: mesmos nomes, na mesma ordem de gravidade.</summary>
public sealed class NotificationMappingTests
{
    [Fact]
    public void EverySeverityMapsToThePublicOneWithTheSameName()
    {
        Assert.Equal(Enum.GetNames<DomainSeverity>(), Enum.GetNames<PublicSeverity>());
        Assert.All(Enum.GetValues<DomainSeverity>(), severity =>
        {
            Assert.Equal(severity.ToString(), severity.ToContract().ToString());
            Assert.Equal(severity, severity.ToContract().ToDomain());
        });
    }

    [Fact]
    public void EveryKindMapsToThePublicOneWithTheSameName()
    {
        Assert.Equal(Enum.GetNames<DomainKind>(), Enum.GetNames<PublicKind>());
        Assert.All(Enum.GetValues<DomainKind>(), kind => Assert.Equal(kind.ToString(), kind.ToContract().ToString()));
    }

    [Fact]
    public void TheMostSevereLevelHasTheLowestValue()
    {
        Assert.True(PublicSeverity.Critical < PublicSeverity.Warning);
        Assert.True(PublicSeverity.Warning < PublicSeverity.Info);
        Assert.True(PublicSeverity.Info < PublicSeverity.Positive);
    }
}
