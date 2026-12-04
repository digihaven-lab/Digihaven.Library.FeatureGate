using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public class FeatureExpiryMonitorTests
{
    private static readonly DateTimeOffset Before = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset After = new(2027, 1, 2, 0, 0, 0, TimeSpan.Zero);

    private readonly RecordingDiagnostics _diagnostics = new();

    private static Feature Expiring(string name, string expiresOn = "2027-01-01T00:00:00Z")
    {
        return new Feature(new FeatureName(name), FeatureType.Boolean, new BooleanBehaviour(true), null, null,
            FeatureSettings.Default,
            expiry: new FeatureExpiry(UtcInstant.Parse(expiresOn, "ExpiresOn"), new BooleanBehaviour(false)));
    }

    [Fact]
    public void Observe_NotExpiredOrNoExpiry_ReportsNothing()
    {
        var monitor = new FeatureExpiryMonitor(_diagnostics);

        monitor.Observe(Expiring("Old"), Before).ShouldBeFalse();
        monitor.Observe(TestFeatures.Local("Plain", new BooleanBehaviour(true)), After).ShouldBeFalse();
        _diagnostics.Expirations.ShouldBeEmpty();
    }

    [Fact]
    public void Observe_Expired_ReportsOncePerExpiryDate()
    {
        var monitor = new FeatureExpiryMonitor(_diagnostics);

        monitor.Observe(Expiring("Old"), After).ShouldBeTrue();
        monitor.Observe(Expiring("old"), After).ShouldBeFalse();
        monitor.Observe(Expiring("Old", "2027-01-02T00:00:00Z"), After).ShouldBeTrue(); // a new date after a reload

        _diagnostics.Expirations.Select(e => e.ExpiresOn).ShouldBe(
        [
            new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero)
        ]);
    }

    [Fact]
    public void ObserveAll_ReturnsNewlyExpiredFeatures()
    {
        var monitor = new FeatureExpiryMonitor(_diagnostics);
        var catalog = TestFeatures.Catalog(
            Expiring("Old"),
            Expiring("Later", "2028-01-01T00:00:00Z"),
            TestFeatures.Local("Plain", new BooleanBehaviour(true)));

        monitor.ObserveAll(catalog, After).Select(n => n.Value).ShouldBe(["Old"]);
        monitor.ObserveAll(catalog, After).ShouldBeEmpty();
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var monitor = new FeatureExpiryMonitor(_diagnostics);

        Should.Throw<ArgumentNullException>(() => new FeatureExpiryMonitor(null!));
        Should.Throw<ArgumentNullException>(() => monitor.Observe(null!, After));
        Should.Throw<ArgumentNullException>(() => monitor.ObserveAll(null!, After));
    }
}
