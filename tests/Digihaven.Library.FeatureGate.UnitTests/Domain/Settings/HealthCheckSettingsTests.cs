using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Settings;

public class HealthCheckSettingsTests
{
    [Fact]
    public void Default_IsDisabledFiveMinutes()
    {
        HealthCheckSettings.Default.Enabled.ShouldBeFalse();
        HealthCheckSettings.Default.MaxStaleness.ShouldBe(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void Constructor_NonPositiveStaleness_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new HealthCheckSettings(true, TimeSpan.Zero))
            .Message.ShouldContain("HealthCheck:MaxStaleness");
    }

    [Fact]
    public void Apply_Null_ReturnsSameInstance()
    {
        HealthCheckSettings.Default.Apply(null).ShouldBeSameAs(HealthCheckSettings.Default);
    }

    [Fact]
    public void Apply_PartialOverride_ReplacesOnlySetProperties()
    {
        var global = new HealthCheckSettings(true, TimeSpan.FromMinutes(2));

        global.Apply(new HealthCheckOverride(false, null))
            .ShouldBe(new HealthCheckSettings(false, TimeSpan.FromMinutes(2)));
        global.Apply(new HealthCheckOverride(null, TimeSpan.FromSeconds(1)))
            .ShouldBe(new HealthCheckSettings(true, TimeSpan.FromSeconds(1)));
    }
}
