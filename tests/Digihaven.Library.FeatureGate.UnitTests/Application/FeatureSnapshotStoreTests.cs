using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public class FeatureSnapshotStoreTests
{
    private static readonly FeatureName Search = new("Search");
    private static readonly FeatureName Local = new("Local");

    private static readonly DateTimeOffset Received = new(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);

    private static StubCatalogSource Source()
    {
        return new StubCatalogSource(TestFeatures.Catalog(
            TestFeatures.Remote("Search", new SelectorBehaviour(1)),
            TestFeatures.Local("Local", new SelectorBehaviour(7))));
    }

    private static IFeatureBehaviour BehaviourOf(FeatureSnapshotStore store, FeatureName name)
    {
        store.Current.TryGet(name, out var feature).ShouldBeTrue();
        return feature!.Behaviour;
    }

    [Fact]
    public void Constructor_StartsWithSourceCatalog()
    {
        var source = Source();
        using var store = new FeatureSnapshotStore(source);

        store.Current.ShouldBeSameAs(source.Current);
    }

    [Fact]
    public void ApplyRemote_RemoteFeature_OverridesAppsettingsValue()
    {
        using var store = new FeatureSnapshotStore(Source());

        store.ApplyRemote(Search, new SelectorBehaviour(2), DateTimeOffset.UnixEpoch).ShouldBeTrue();

        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(2));
        BehaviourOf(store, Local).ShouldBe(new SelectorBehaviour(7));
    }

    [Fact]
    public void ApplyRemote_LocalOrUnknownFeature_IsIgnored()
    {
        using var store = new FeatureSnapshotStore(Source());

        store.ApplyRemote(Local, new SelectorBehaviour(2), DateTimeOffset.UnixEpoch).ShouldBeFalse();
        store.ApplyRemote(new FeatureName("Unknown"), new SelectorBehaviour(2), DateTimeOffset.UnixEpoch)
            .ShouldBeFalse();

        BehaviourOf(store, Local).ShouldBe(new SelectorBehaviour(7));
    }

    [Fact]
    public void ApplyRemote_OtherType_ThrowsAndPublishesNothing()
    {
        using var store = new FeatureSnapshotStore(Source());
        var before = store.Current;

        Should.Throw<InvalidFeatureDefinitionException>(() =>
            store.ApplyRemote(Search, new BooleanBehaviour(true), DateTimeOffset.UnixEpoch));

        store.Current.ShouldBeSameAs(before);
    }

    [Fact]
    public void ApplyRemote_NullArguments_Throw()
    {
        using var store = new FeatureSnapshotStore(Source());

        Should.Throw<ArgumentNullException>(() =>
            store.ApplyRemote(null!, new SelectorBehaviour(1), DateTimeOffset.UnixEpoch));
        Should.Throw<ArgumentNullException>(() => store.ApplyRemote(Search, null!, DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void ClearRemote_RestoresAppsettingsValue()
    {
        using var store = new FeatureSnapshotStore(Source());
        store.ApplyRemote(Search, new SelectorBehaviour(2), DateTimeOffset.UnixEpoch);

        store.ClearRemote(Search);

        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(1));
    }

    [Fact]
    public void ClearRemote_WithoutOverride_KeepsSnapshot()
    {
        using var store = new FeatureSnapshotStore(Source());
        var before = store.Current;

        store.ClearRemote(Search);

        store.Current.ShouldBeSameAs(before);
        Should.Throw<ArgumentNullException>(() => store.ClearRemote(null!));
    }

    [Fact]
    public void ReplaceCatalog_KeepsOverrideOfStillRemoteFeatureWithSameType()
    {
        var source = Source();
        using var store = new FeatureSnapshotStore(source);
        store.ApplyRemote(Search, new SelectorBehaviour(2), DateTimeOffset.UnixEpoch);

        source.Push(TestFeatures.Catalog(TestFeatures.Remote("Search", new SelectorBehaviour(10))));

        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(2));
        store.Current.TryGet(Local, out _).ShouldBeFalse();
    }

    [Fact]
    public void ReplaceCatalog_DropsOverrideWhenFeatureIsNoLongerRemote()
    {
        var source = Source();
        using var store = new FeatureSnapshotStore(source);
        store.ApplyRemote(Search, new SelectorBehaviour(2), DateTimeOffset.UnixEpoch);

        source.Push(TestFeatures.Catalog(TestFeatures.Local("Search", new SelectorBehaviour(10))));

        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(10));
    }

    [Fact]
    public void ReplaceCatalog_DropsOverrideWhenTypeChangedOrFeatureRemoved()
    {
        var source = Source();
        using var store = new FeatureSnapshotStore(source);
        store.ApplyRemote(Search, new SelectorBehaviour(2), DateTimeOffset.UnixEpoch);

        source.Push(TestFeatures.Catalog(TestFeatures.Remote("Search", new StringSelectorBehaviour("v2"))));
        BehaviourOf(store, Search).ShouldBe(new StringSelectorBehaviour("v2"));

        source.Push(FeatureCatalog.Empty);
        store.Current.Features.ShouldBeEmpty();
    }

    [Fact]
    public void ReplaceCatalog_Null_Throws()
    {
        using var store = new FeatureSnapshotStore(Source());

        Should.Throw<ArgumentNullException>(() => store.ReplaceCatalog(null!));
    }

    [Fact]
    public void Dispose_DisposesSubscription()
    {
        var source = Source();
        var store = new FeatureSnapshotStore(source);

        store.Dispose();

        source.SubscriptionDisposed.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_NullSource_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new FeatureSnapshotStore(null!));
    }

    private static StubCatalogSource SourceWithMaxAge(TimeSpan? maxAge)
    {
        return new StubCatalogSource(TestFeatures.Catalog(
            TestFeatures.Remote("Search", new SelectorBehaviour(1), lastKnownGoodMaxAge: maxAge),
            TestFeatures.Local("Local", new SelectorBehaviour(7))));
    }

    [Fact]
    public void TryGetRemote_ReturnsTheAppliedValueAndItsAge()
    {
        using var store = new FeatureSnapshotStore(Source());

        store.TryGetRemote(Search, out _).ShouldBeFalse();
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);

        store.TryGetRemote(Search, out var remote).ShouldBeTrue();
        remote.ShouldBe(new RemoteOverride(new SelectorBehaviour(2), Received, false));
    }

    [Fact]
    public void KeepLastKnownGood_RecentValue_IsKeptAndFlagged()
    {
        using var store = new FeatureSnapshotStore(Source());
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);

        var kept = store.KeepLastKnownGood(Search, Received.AddMinutes(10), TimeSpan.FromMinutes(10));

        kept.ShouldBe(new RemoteOverride(new SelectorBehaviour(2), Received, true));
        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(2));
        store.TryGetRemote(Search, out var remote).ShouldBeTrue();
        remote.IsLastKnownGood.ShouldBeTrue();
    }

    [Fact]
    public void KeepLastKnownGood_TooOldOrMissing_ReturnsNull()
    {
        using var store = new FeatureSnapshotStore(Source());

        store.KeepLastKnownGood(Search, Received, TimeSpan.FromMinutes(10)).ShouldBeNull();

        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);
        store.KeepLastKnownGood(Search, Received.AddMinutes(11), TimeSpan.FromMinutes(10)).ShouldBeNull();
        store.TryGetRemote(Search, out var remote).ShouldBeTrue();
        remote.IsLastKnownGood.ShouldBeFalse(); // the caller decides to clear it
        Should.Throw<ArgumentNullException>(() => store.KeepLastKnownGood(null!, Received, TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void ApplyRemote_AfterLastKnownGood_ClearsTheFlag()
    {
        using var store = new FeatureSnapshotStore(Source());
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);
        store.KeepLastKnownGood(Search, Received, TimeSpan.FromMinutes(10));

        store.ApplyRemote(Search, new SelectorBehaviour(3), Received.AddMinutes(1));

        store.TryGetRemote(Search, out var remote).ShouldBeTrue();
        remote.IsLastKnownGood.ShouldBeFalse();
    }

    [Fact]
    public void ExpireLastKnownGood_DropsOnlyFlaggedValuesOlderThanMaxAge()
    {
        using var store = new FeatureSnapshotStore(SourceWithMaxAge(TimeSpan.FromMinutes(10)));
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);

        store.ExpireLastKnownGood(Received.AddHours(1)).ShouldBeEmpty(); // a healthy value never expires here
        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(2));

        store.KeepLastKnownGood(Search, Received.AddMinutes(5), TimeSpan.FromMinutes(10));
        store.ExpireLastKnownGood(Received.AddMinutes(10)).ShouldBeEmpty();
        store.ExpireLastKnownGood(Received.AddMinutes(11)).ShouldBe([Search]);

        BehaviourOf(store, Search).ShouldBe(new SelectorBehaviour(1));
        store.TryGetRemote(Search, out _).ShouldBeFalse();
    }

    [Fact]
    public void ExpireLastKnownGood_MaxAgeRemovedByReload_DropsAtOnce()
    {
        var source = SourceWithMaxAge(TimeSpan.FromMinutes(10));
        using var store = new FeatureSnapshotStore(source);
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);
        store.KeepLastKnownGood(Search, Received, TimeSpan.FromMinutes(10));

        source.Push(SourceWithMaxAge(null).Current);

        store.ExpireLastKnownGood(Received).ShouldBe([Search]);
    }

    private static List<string[]> RecordChanges(FeatureSnapshotStore store)
    {
        var changes = new List<string[]>();
        store.Changed += names => changes.Add([.. names.Select(n => n.Value).Order()]);
        return changes;
    }

    [Fact]
    public void Changed_RemoteValueAppliedOrDropped_ReportsTheFeature()
    {
        using var store = new FeatureSnapshotStore(Source());
        var changes = RecordChanges(store);

        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received.AddMinutes(1)); // same value: no change
        store.ClearRemote(Search);
        store.ClearRemote(Search); // nothing to clear: no change

        changes.ShouldBe([["Search"], ["Search"]]);
    }

    [Fact]
    public void Changed_Reload_ReportsChangedAddedAndRemovedFeatures()
    {
        var source = Source();
        using var store = new FeatureSnapshotStore(source);
        var changes = RecordChanges(store);

        source.Push(TestFeatures.Catalog(
            TestFeatures.Remote("Search", new SelectorBehaviour(1)), // unchanged
            TestFeatures.Local("Added", new SelectorBehaviour(1)))); // Local removed, Added added
        source.Push(source.Current); // identical reload: no event

        changes.ShouldBe([["Added", "Local"]]);
    }

    [Fact]
    public void Changed_LastKnownGoodExpired_ReportsTheFeature()
    {
        using var store = new FeatureSnapshotStore(SourceWithMaxAge(TimeSpan.FromMinutes(10)));
        store.ApplyRemote(Search, new SelectorBehaviour(2), Received);
        store.KeepLastKnownGood(Search, Received, TimeSpan.FromMinutes(10));
        var changes = RecordChanges(store);

        store.ExpireLastKnownGood(Received.AddMinutes(1));
        store.ExpireLastKnownGood(Received.AddMinutes(11));

        changes.ShouldBe([["Search"]]);
    }
}
