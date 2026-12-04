using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.UnitTests.Application.Ports.Driving;

public class FeatureDetailsTests
{
    [Fact]
    public void Constructor_ExposesEveryValue()
    {
        var at = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);

        var details = new FeatureDetails(
            "Search", FeatureType.Selector, FeatureValueSource.LastKnownGood, "Search version", "team-search",
            at.AddDays(30),
            "Http", "search-version", at, at.AddMinutes(1), at.AddMinutes(2), "500");

        details.Name.ShouldBe("Search");
        details.Type.ShouldBe(FeatureType.Selector);
        details.ValueSource.ShouldBe(FeatureValueSource.LastKnownGood);
        details.IsExpired.ShouldBeFalse();
        details.Description.ShouldBe("Search version");
        details.Owner.ShouldBe("team-search");
        details.ExpiresOn.ShouldBe(at.AddDays(30));
        details.RemoteSource.ShouldBe("Http");
        details.RemoteKey.ShouldBe("search-version");
        details.RemoteValueReceivedAt.ShouldBe(at);
        details.LastSuccessfulRefresh.ShouldBe(at.AddMinutes(1));
        details.LastFailedRefresh.ShouldBe(at.AddMinutes(2));
        details.LastRefreshError.ShouldBe("500");
    }

    [Fact]
    public void IsExpired_FollowsTheValueSource()
    {
        new FeatureDetails("Old", FeatureType.Boolean, FeatureValueSource.Expired).IsExpired.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Constructor_BlankName_Throws(string? name)
    {
        Should.Throw<ArgumentException>(() =>
            new FeatureDetails(name!, FeatureType.Boolean, FeatureValueSource.Appsettings));
    }
}
