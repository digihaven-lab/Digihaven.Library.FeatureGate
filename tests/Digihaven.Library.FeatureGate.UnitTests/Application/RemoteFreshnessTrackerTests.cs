using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public class RemoteFreshnessTrackerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero));

    private static FeatureCatalog Catalog(bool polling)
    {
        return TestFeatures.Catalog(
            TestFeatures.Remote("Checked", new SelectorBehaviour(1), polling: polling, healthCheck: true,
                maxStaleness: TimeSpan.FromMinutes(1)),
            TestFeatures.Remote("Unchecked", new SelectorBehaviour(1), healthCheck: false),
            TestFeatures.Local("Local", new SelectorBehaviour(1)));
    }

    [Fact]
    public void RecordSuccess_StoresCurrentTime()
    {
        var tracker = new RemoteFreshnessTracker(_time);
        var name = new FeatureName("Checked");

        tracker.GetLastSuccess(name).ShouldBeNull();
        tracker.RecordSuccess(name);

        tracker.GetLastSuccess(name).ShouldBe(_time.GetUtcNow());
    }

    [Fact]
    public void Evaluate_OnlyIncludesRemoteFeaturesWithHealthCheckEnabled()
    {
        var report = new RemoteFreshnessTracker(_time).Evaluate(Catalog(true));

        report.Select(f => f.Name.Value).ShouldBe(["Checked"]);
    }

    [Fact]
    public void Evaluate_PolledFeature_NeverSucceeded_IsStaleAfterMaxStalenessSinceStart()
    {
        var tracker = new RemoteFreshnessTracker(_time);

        tracker.Evaluate(Catalog(true)).Single().IsStale.ShouldBeFalse();

        _time.Advance(TimeSpan.FromMinutes(2));

        var freshness = tracker.Evaluate(Catalog(true)).Single();
        freshness.IsStale.ShouldBeTrue();
        freshness.LastSuccess.ShouldBeNull();
    }

    [Fact]
    public void Evaluate_PolledFeature_IsStaleWhenLastSuccessIsTooOld()
    {
        var tracker = new RemoteFreshnessTracker(_time);
        tracker.RecordSuccess(new FeatureName("Checked"));

        _time.Advance(TimeSpan.FromSeconds(30));
        tracker.Evaluate(Catalog(true)).Single().IsStale.ShouldBeFalse();

        _time.Advance(TimeSpan.FromSeconds(31));
        tracker.Evaluate(Catalog(true)).Single().IsStale.ShouldBeTrue();
    }

    [Fact]
    public void Evaluate_FetchedOnceFeature_StaysFreshAfterASuccess()
    {
        var tracker = new RemoteFreshnessTracker(_time);
        tracker.RecordSuccess(new FeatureName("Checked"));

        _time.Advance(TimeSpan.FromDays(1));

        tracker.Evaluate(Catalog(false)).Single().IsStale.ShouldBeFalse();
    }

    [Fact]
    public void Evaluate_FetchedOnceFeature_NeverSucceeded_IsStaleAfterMaxStaleness()
    {
        var tracker = new RemoteFreshnessTracker(_time);
        tracker.Evaluate(Catalog(false)).Single().IsStale.ShouldBeFalse();

        _time.Advance(TimeSpan.FromMinutes(2));

        tracker.Evaluate(Catalog(false)).Single().IsStale.ShouldBeTrue();
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => new RemoteFreshnessTracker(null!));
        Should.Throw<ArgumentNullException>(() => new RemoteFreshnessTracker(_time).Evaluate(null!));
    }

    [Fact]
    public void RecordFailure_IsKeptUntilTheNextSuccess()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero));
        var tracker = new RemoteFreshnessTracker(time);
        var name = new FeatureName("Search");

        tracker.GetLastFailure(name).ShouldBeNull();
        tracker.RecordFailure(name, "500");
        tracker.GetLastFailure(name).ShouldBe(new RefreshFailure(time.GetUtcNow(), "500"));

        tracker.RecordSuccess(name);
        tracker.GetLastFailure(name).ShouldBeNull();
    }
}
