using Digihaven.Library.FeatureGate.Adapters.Driving.HealthChecks;
using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Time.Testing;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driving.HealthChecks;

public sealed class RemoteFreshnessHealthCheckTests : IDisposable
{
    private readonly RemoteFreshnessHealthCheck _check;
    private readonly FeatureSnapshotStore _store;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero));
    private readonly RemoteFreshnessTracker _tracker;

    public RemoteFreshnessHealthCheckTests()
    {
        _store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(
            TestFeatures.Remote("Search", new SelectorBehaviour(1), healthCheck: true,
                maxStaleness: TimeSpan.FromMinutes(1)),
            TestFeatures.Remote("Theme", new StringSelectorBehaviour("dark"), healthCheck: true,
                maxStaleness: TimeSpan.FromMinutes(10)))));
        _tracker = new RemoteFreshnessTracker(_time);
        _check = new RemoteFreshnessHealthCheck(_store, _tracker);
    }

    public void Dispose()
    {
        _store.Dispose();
    }

    [Fact]
    public async Task CheckHealthAsync_AllFresh_IsHealthyWithData()
    {
        _tracker.RecordSuccess(new FeatureName("Search"));

        var result = await _check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Data["Search"].ShouldBe("2026-12-04T00:00:00.0000000+00:00");
        result.Data["Theme"].ShouldBe("never");
    }

    [Fact]
    public async Task CheckHealthAsync_OneStale_IsDegradedNamingIt()
    {
        _time.Advance(TimeSpan.FromMinutes(2));

        var result = await _check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(HealthStatus.Degraded);
        var description = result.Description.ShouldNotBeNull();
        description.ShouldContain("stale: Search.");
        description.ShouldNotContain("Theme");
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => new RemoteFreshnessHealthCheck(null!, _tracker));
        Should.Throw<ArgumentNullException>(() => new RemoteFreshnessHealthCheck(_store, null!));
    }
}
