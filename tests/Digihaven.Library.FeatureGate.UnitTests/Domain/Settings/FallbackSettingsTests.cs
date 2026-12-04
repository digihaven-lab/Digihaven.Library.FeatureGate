using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Settings;

public class FallbackSettingsTests
{
    [Fact]
    public void Default_DropsTheRemoteValueAtOnce()
    {
        FallbackSettings.Default.LastKnownGoodMaxAge.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_NotPositive_Throws(int seconds)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new FallbackSettings(TimeSpan.FromSeconds(seconds)))
            .Message.ShouldContain("'Fallback:LastKnownGoodMaxAge' must be greater than zero");
    }

    [Fact]
    public void Apply_SetValueWins_UnsetValueIsKept()
    {
        var global = FallbackSettings.Default.Apply(new FallbackOverride(TimeSpan.FromMinutes(30)));

        global.LastKnownGoodMaxAge.ShouldBe(TimeSpan.FromMinutes(30));
        global.Apply(new FallbackOverride(TimeSpan.FromMinutes(5))).LastKnownGoodMaxAge
            .ShouldBe(TimeSpan.FromMinutes(5));
        global.Apply(new FallbackOverride(null)).ShouldBe(global);
        global.Apply(null).ShouldBeSameAs(global);
    }
}
