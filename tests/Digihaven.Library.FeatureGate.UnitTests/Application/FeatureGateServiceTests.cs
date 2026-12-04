using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public sealed class FeatureGateServiceTests : IDisposable
{
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FeatureGateService _gate;
    private readonly IRandomSource _random = Substitute.For<IRandomSource>();
    private readonly FeatureSnapshotStore _store;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero));

    public FeatureGateServiceTests()
    {
        var schedule = new Schedule<int>(0,
            [new ScheduleWindow<int>(UtcInstant.Parse("2026-12-01T00:00:00Z", "From"), null, 1)]);
        var stringSchedule = new Schedule<string>("none",
            [new ScheduleWindow<string>(UtcInstant.Parse("2026-12-20T00:00:00Z", "From"), null, "christmas")]);

        _store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(
            TestFeatures.Local("NewCheckout", new BooleanBehaviour(true), "New checkout flow"),
            TestFeatures.Local("BetaUi", new PercentageBehaviour(25)),
            TestFeatures.Local("Pricing", new RangedBehaviour([10, 60, 30])),
            TestFeatures.Local("ApiVersion", new SelectorBehaviour(2)),
            TestFeatures.Local("Theme", new StringSelectorBehaviour("dark")),
            TestFeatures.Local("Campaign", new ScheduledSelectorBehaviour(schedule)),
            TestFeatures.Local("Banner", new ScheduledStringSelectorBehaviour(stringSchedule)))));

        _gate = new FeatureGateService(_store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);
    }

    public void Dispose()
    {
        _store.Dispose();
    }

    [Fact]
    public void Features_ListsEveryDeclaredName()
    {
        _gate.Features.ShouldBe(["NewCheckout", "BetaUi", "Pricing", "ApiVersion", "Theme", "Campaign", "Banner"],
            true);
    }

    [Fact]
    public void IsEnabled_Boolean_ReturnsValue()
    {
        _gate.IsEnabled("newcheckout").ShouldBeTrue();
    }

    [Fact]
    public void IsEnabled_Percentage_RollsOnEveryCall()
    {
        _random.NextDouble().Returns(0.1, 0.9);

        _gate.IsEnabled("BetaUi").ShouldBeTrue();
        _gate.IsEnabled("BetaUi").ShouldBeFalse();
    }

    [Fact]
    public void GetSelector_Ranged_ReturnsBucketOfRoll()
    {
        _random.NextDouble().Returns(0.05, 0.5, 0.95);

        _gate.GetSelector("Pricing").ShouldBe(1);
        _gate.GetSelector("Pricing").ShouldBe(2);
        _gate.GetSelector("Pricing").ShouldBe(3);
    }

    [Fact]
    public void GetSelector_SelectorAndScheduled_ReturnValues()
    {
        _gate.GetSelector("ApiVersion").ShouldBe(2);
        _gate.GetSelector("Campaign").ShouldBe(1);
    }

    [Fact]
    public void GetStringSelector_FollowsTime()
    {
        _gate.GetStringSelector("Theme").ShouldBe("dark");
        _gate.GetStringSelector("Banner").ShouldBe("none");

        _time.Advance(TimeSpan.FromDays(10));

        _gate.GetStringSelector("Banner").ShouldBe("christmas");
    }

    [Fact]
    public void GetDescription_ReturnsDescriptionOrNull()
    {
        _gate.GetDescription("NewCheckout").ShouldBe("New checkout flow");
        _gate.GetDescription("Theme").ShouldBeNull();
    }

    [Theory]
    [InlineData("ApiVersion", "Use GetSelector.")]
    [InlineData("Theme", "Use GetStringSelector.")]
    public void IsEnabled_NonBooleanFeature_ThrowsWithHint(string name, string hint)
    {
        Should.Throw<FeatureGateException>(() => _gate.IsEnabled(name)).Message.ShouldContain(hint);
    }

    [Fact]
    public void GetSelector_BooleanFeature_ThrowsWithHint()
    {
        Should.Throw<FeatureGateException>(() => _gate.GetSelector("NewCheckout")).Message
            .ShouldContain("Use IsEnabled.");
    }

    [Fact]
    public void GetStringSelector_IntegerFeature_ThrowsWithHint()
    {
        Should.Throw<FeatureGateException>(() => _gate.GetStringSelector("Campaign"))
            .Message.ShouldContain("is of type ScheduledSelector and cannot be read with GetStringSelector");
    }

    [Fact]
    public void Read_UnknownFeature_Throws()
    {
        Should.Throw<FeatureGateException>(() => _gate.IsEnabled("Nope")).Message.ShouldContain("is not declared");
        Should.Throw<FeatureGateException>(() => _gate.GetDescription("Nope"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Read_BlankName_ThrowsArgumentException(string? name)
    {
        Should.Throw<ArgumentException>(() => _gate.GetSelector(name!));
    }

    [Fact]
    public void Read_UsesLatestSnapshot()
    {
        _store.ApplyRemote(new FeatureName("ApiVersion"), new SelectorBehaviour(3), DateTimeOffset.UnixEpoch)
            .ShouldBeFalse(); // local feature: not overridable
        _gate.GetSelector("ApiVersion").ShouldBe(2);
    }

    [Fact]
    public void Constructor_NullStore_Throws()
    {
        var expiry = new FeatureExpiryMonitor(_diagnostics);

        var tracker = new RemoteFreshnessTracker(_time);

        Should.Throw<ArgumentNullException>(() =>
            new FeatureGateService(null!, _random, _time, expiry, tracker, _diagnostics));
        Should.Throw<ArgumentNullException>(() =>
            new FeatureGateService(_store, _random, _time, null!, tracker, _diagnostics));
        Should.Throw<ArgumentNullException>(() =>
            new FeatureGateService(_store, _random, _time, expiry, null!, _diagnostics));
        Should.Throw<ArgumentNullException>(() =>
            new FeatureGateService(_store, _random, _time, expiry, tracker, null!));
    }

    [Fact]
    public void Read_ExpiredFeature_ReturnsExpiredValueAndReportsOnce()
    {
        var expiry = new FeatureExpiry(UtcInstant.Parse("2026-12-15T00:00:00Z", "ExpiresOn"),
            new BooleanBehaviour(false));
        var remote = TestFeatures.Remote("Legacy", new BooleanBehaviour(true));
        var feature = new Feature(remote.Name, remote.Type, remote.Behaviour, null, remote.Remote, remote.Settings,
            "team", expiry);
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(feature)));
        var gate = new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);
        store.ApplyRemote(feature.Name, new BooleanBehaviour(true), DateTimeOffset.UnixEpoch).ShouldBeTrue();

        gate.IsEnabled("Legacy").ShouldBeTrue();
        _diagnostics.Expirations.ShouldBeEmpty();

        _time.Advance(TimeSpan.FromDays(5)); // 2026-12-15: expired, the remote value is ignored
        gate.IsEnabled("Legacy").ShouldBeFalse();
        gate.IsEnabled("Legacy").ShouldBeFalse();

        _diagnostics.Expirations.ShouldHaveSingleItem().Feature.ShouldBe("Legacy");
    }

    [Fact]
    public void Read_ExpiredFeature_WrongMethod_StillThrowsWithHint()
    {
        var expiry = new FeatureExpiry(UtcInstant.Parse("2026-12-01T00:00:00Z", "ExpiresOn"), new SelectorBehaviour(0));
        var feature = new Feature(new FeatureName("Old"), FeatureType.Ranged, new RangedBehaviour([100]), null, null,
            FeatureSettings.Default, expiry: expiry);
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(feature)));
        var gate = new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);

        gate.GetSelector("Old").ShouldBe(0);
        Should.Throw<FeatureGateException>(() => gate.IsEnabled("Old")).Message.ShouldContain("Use GetSelector");
    }

    private FeatureGateService StickyGate(params Feature[] features)
    {
        var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(features)));
        return new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);
    }

    [Fact]
    public void IsEnabled_StickyPercentage_SameKeySameAnswer()
    {
        var gate = StickyGate(TestFeatures.Local("BetaUi", new StickyPercentageBehaviour(50)));

        // StickyHash: Roll(BetaUi, alice) = 0.32 (< 50%), Roll(BetaUi, Alice) = 0.74 (>= 50%).
        gate.IsEnabled("BetaUi", "alice").ShouldBeTrue();
        gate.IsEnabled("betaui", "alice").ShouldBeTrue();
        gate.IsEnabled("BetaUi", "Alice").ShouldBeFalse();
        _random.DidNotReceive().NextDouble();
    }

    [Fact]
    public void GetSelector_StickyRanged_UsesTheKeyedRoll()
    {
        var gate = StickyGate(TestFeatures.Local("BetaUi", new StickyRangedBehaviour([30, 40, 30])));

        gate.GetSelector("BetaUi", "alice").ShouldBe(2); // 0.32 falls in [30, 70)
        gate.GetSelector("BetaUi", "Alice").ShouldBe(3); // 0.74 falls in [70, 100)
    }

    [Fact]
    public void Read_StickyWithoutKey_ThrowsWithHint()
    {
        var gate = StickyGate(
            TestFeatures.Local("Rollout", new StickyPercentageBehaviour(50)),
            TestFeatures.Local("Variant", new StickyRangedBehaviour([50, 50])));

        Should.Throw<FeatureGateException>(() => gate.IsEnabled("Rollout")).Message
            .ShouldContain("Use IsEnabled(name, key)");
        Should.Throw<FeatureGateException>(() => gate.GetSelector("Variant")).Message
            .ShouldContain("Use GetSelector(name, key)");
    }

    [Fact]
    public void Read_KeyOnNonStickyFeature_IsIgnored()
    {
        _random.NextDouble().Returns(0.5);

        _gate.IsEnabled("NewCheckout", "alice").ShouldBeTrue();
        _gate.GetSelector("ApiVersion", "alice").ShouldBe(2);
        _gate.GetSelector("Pricing", "alice").ShouldBe(2); // Ranged still rolls at random
    }

    [Fact]
    public void Read_NullKey_Throws()
    {
        Should.Throw<ArgumentNullException>(() => _gate.IsEnabled("NewCheckout", null!));
        Should.Throw<ArgumentNullException>(() => _gate.GetSelector("ApiVersion", null!));
    }

    [Fact]
    public void Read_StickyWrongMethod_HintsTheRightOne()
    {
        var gate = StickyGate(
            TestFeatures.Local("Rollout", new StickyPercentageBehaviour(50)),
            TestFeatures.Local("Variant", new StickyRangedBehaviour([50, 50])));

        Should.Throw<FeatureGateException>(() => gate.GetSelector("Rollout", "alice")).Message
            .ShouldContain("Use IsEnabled.");
        Should.Throw<FeatureGateException>(() => gate.IsEnabled("Variant", "alice")).Message
            .ShouldContain("Use GetSelector.");
    }

    [Fact]
    public void Read_ExpiredStickyFeature_NeedsNoKey()
    {
        var expiry = new FeatureExpiry(UtcInstant.Parse("2026-12-01T00:00:00Z", "ExpiresOn"),
            new BooleanBehaviour(true));
        var gate = StickyGate(new Feature(new FeatureName("Rollout"), FeatureType.StickyPercentage,
            new StickyPercentageBehaviour(0), null, null, FeatureSettings.Default, expiry: expiry));

        gate.IsEnabled("Rollout").ShouldBeTrue();
        gate.IsEnabled("Rollout", "alice").ShouldBeTrue();
    }

    [Fact]
    public void GetDetails_LocalFeature_ComesFromAppsettings()
    {
        var details = _gate.GetDetails("newcheckout");

        details.Name.ShouldBe("NewCheckout");
        details.Type.ShouldBe(FeatureType.Boolean);
        details.ValueSource.ShouldBe(FeatureValueSource.Appsettings);
        details.Description.ShouldBe("New checkout flow");
        details.RemoteSource.ShouldBeNull();
        details.RemoteValueReceivedAt.ShouldBeNull();
        details.LastSuccessfulRefresh.ShouldBeNull();
    }

    [Fact]
    public void GetDetails_RemoteFeature_ShowsValueSourceAndRefreshes()
    {
        var feature = TestFeatures.Remote("Search", new SelectorBehaviour(1), "Http", "search-version");
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(feature)));
        var tracker = new RemoteFreshnessTracker(_time);
        var gate = new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics), tracker,
            _diagnostics);
        var receivedAt = _time.GetUtcNow();

        tracker.RecordSuccess(feature.Name);
        store.ApplyRemote(feature.Name, new SelectorBehaviour(2), receivedAt);
        var remote = gate.GetDetails("Search");
        remote.ValueSource.ShouldBe(FeatureValueSource.Remote);
        remote.RemoteSource.ShouldBe("Http");
        remote.RemoteKey.ShouldBe("search-version");
        remote.RemoteValueReceivedAt.ShouldBe(receivedAt);
        remote.LastSuccessfulRefresh.ShouldBe(receivedAt);
        remote.LastFailedRefresh.ShouldBeNull();

        _time.Advance(TimeSpan.FromMinutes(1));
        tracker.RecordFailure(feature.Name, "500");
        store.KeepLastKnownGood(feature.Name, _time.GetUtcNow(), TimeSpan.FromMinutes(5));
        var kept = gate.GetDetails("Search");
        kept.ValueSource.ShouldBe(FeatureValueSource.LastKnownGood);
        kept.LastFailedRefresh.ShouldBe(_time.GetUtcNow());
        kept.LastRefreshError.ShouldBe("500");
    }

    [Fact]
    public void GetDetails_ExpiredFeature_IsExpired()
    {
        var expiry = new FeatureExpiry(UtcInstant.Parse("2026-12-01T00:00:00Z", "ExpiresOn"),
            new BooleanBehaviour(false));
        var gate = StickyGate(new Feature(new FeatureName("Old"), FeatureType.Boolean, new BooleanBehaviour(true), null,
            null, FeatureSettings.Default, "team", expiry));

        var details = gate.GetDetails("Old");

        details.ValueSource.ShouldBe(FeatureValueSource.Expired);
        details.IsExpired.ShouldBeTrue();
        details.Owner.ShouldBe("team");
        details.ExpiresOn.ShouldBe(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Changed_StoreChange_RaisesWithFeatureNames()
    {
        var feature = TestFeatures.Remote("Search", new SelectorBehaviour(1));
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(feature)));
        var gate = new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);
        var raised = new List<(object? Sender, IReadOnlyCollection<string> Features)>();
        gate.Changed += (sender, args) => raised.Add((sender, args.Features));

        store.ApplyRemote(feature.Name, new SelectorBehaviour(2), _time.GetUtcNow());

        var change = raised.ShouldHaveSingleItem();
        change.Sender.ShouldBeSameAs(gate);
        change.Features.ShouldBe(["Search"]);
    }

    [Fact]
    public void Changed_Expiry_RaisesOnce()
    {
        var expiry = new FeatureExpiry(UtcInstant.Parse("2026-12-15T00:00:00Z", "ExpiresOn"),
            new BooleanBehaviour(false));
        var gate = StickyGate(new Feature(new FeatureName("Old"), FeatureType.Boolean, new BooleanBehaviour(true), null,
            null, FeatureSettings.Default, expiry: expiry));
        var raised = new List<IReadOnlyCollection<string>>();
        gate.Changed += (_, args) => raised.Add(args.Features);

        gate.IsEnabled("Old");
        _time.Advance(TimeSpan.FromDays(5));
        gate.IsEnabled("Old");
        gate.IsEnabled("Old");

        raised.ShouldHaveSingleItem().ShouldBe(["Old"]);
    }

    [Fact]
    public void Changed_HandlerThrows_IsReportedAndOthersStillRun()
    {
        var feature = TestFeatures.Remote("Search", new SelectorBehaviour(1));
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(feature)));
        var gate = new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);
        var secondRan = false;
        gate.Changed += (_, _) => throw new InvalidOperationException("boom");
        gate.Changed += (_, _) => secondRan = true;

        Should.NotThrow(() => store.ApplyRemote(feature.Name, new SelectorBehaviour(2), _time.GetUtcNow()));

        secondRan.ShouldBeTrue();
        _diagnostics.HandlerFailures.ShouldHaveSingleItem().Message.ShouldBe("boom");
    }

    [Fact]
    public void Changed_NoHandler_DoesNothing()
    {
        var feature = TestFeatures.Remote("Search", new SelectorBehaviour(1));
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(feature)));
        _ = new FeatureGateService(store, _random, _time, new FeatureExpiryMonitor(_diagnostics),
            new RemoteFreshnessTracker(_time), _diagnostics);

        Should.NotThrow(() => store.ApplyRemote(feature.Name, new SelectorBehaviour(2), _time.GetUtcNow()));
    }

    [Fact]
    public void Read_TrackedEvaluations_ReportTypeAndVariant()
    {
        _diagnostics.TracksEvaluations = true;
        _random.NextDouble().Returns(0.5);

        _gate.IsEnabled("NewCheckout");
        _gate.GetSelector("Pricing");
        _gate.GetStringSelector("Theme");

        _diagnostics.Evaluations.ShouldBe(
        [
            ("NewCheckout", FeatureType.Boolean, "true"),
            ("Pricing", FeatureType.Ranged, "2"),
            ("Theme", FeatureType.StringSelector, null)
        ]);
    }

    [Fact]
    public void Read_UntrackedEvaluations_ReportNothing()
    {
        _gate.IsEnabled("NewCheckout");
        _gate.GetSelector("ApiVersion");
        _gate.GetStringSelector("Theme");

        _diagnostics.Evaluations.ShouldBeEmpty();
    }
}
