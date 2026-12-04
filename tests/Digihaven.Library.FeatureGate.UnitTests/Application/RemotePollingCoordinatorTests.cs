using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public sealed class RemotePollingCoordinatorTests : IDisposable
{
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly IRandomSource _random = Substitute.For<IRandomSource>(); // 0 by default: no jitter
    private readonly StubCatalogSource _source;
    private readonly FeatureSnapshotStore _store;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero));
    private StubValueProvider _provider;

    public RemotePollingCoordinatorTests()
    {
        _source = new StubCatalogSource(TestFeatures.Catalog(
            TestFeatures.Remote("Fast", new SelectorBehaviour(1), polling: true,
                interval: TimeSpan.FromMilliseconds(200)),
            TestFeatures.Remote("Slow", new SelectorBehaviour(1), polling: true, interval: TimeSpan.FromSeconds(10)),
            TestFeatures.Remote("Once", new SelectorBehaviour(1), polling: false),
            TestFeatures.Local("Local", new SelectorBehaviour(1))));
        _store = new FeatureSnapshotStore(_source);
        _provider = new StubValueProvider("Stub", (string?)null);
    }

    public void Dispose()
    {
        _store.Dispose();
    }

    private RemotePollingCoordinator Create()
    {
        return new RemotePollingCoordinator(
            _store,
            new RefreshRemoteValue([_provider], Substitute.For<IRemoteValueParser>(), _store,
                new RemoteFreshnessTracker(_time), new RecordingDiagnostics(), _time),
            _time,
            new FeatureExpiryMonitor(_diagnostics),
            _random);
    }

    private string[] TakeRequests()
    {
        var names = _provider.Requests.Select(r => r.FeatureName).Order().ToArray();
        _provider.Requests.Clear();
        return names;
    }

    [Fact]
    public async Task PollOnceAsync_FirstCycle_FetchesEveryRemoteFeatureOnce()
    {
        var coordinator = Create();

        var delay = await coordinator.PollOnceAsync(CancellationToken.None);

        TakeRequests().ShouldBe(["Fast", "Once", "Slow"]);
        delay.ShouldBe(TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public async Task PollOnceAsync_LaterCycles_OnlyRefreshDuePolledFeatures()
    {
        var coordinator = Create();
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests();

        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBeEmpty();

        _time.Advance(TimeSpan.FromMilliseconds(200));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBe(["Fast"]);

        _time.Advance(TimeSpan.FromSeconds(10));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBe(["Fast", "Slow"]);
    }

    [Fact]
    public async Task PollOnceAsync_NoPolledFeature_WaitsMaxIdleDelay()
    {
        _source.Push(TestFeatures.Catalog(TestFeatures.Remote("Once", new SelectorBehaviour(1), polling: false)));

        var delay = await Create().PollOnceAsync(CancellationToken.None);

        delay.ShouldBe(RemotePollingCoordinator.MaxIdleDelay);
    }

    [Fact]
    public async Task PollOnceAsync_RefreshSlowerThanInterval_ReturnsZeroDelay()
    {
        _provider = new StubValueProvider("Stub", (_, _) =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(500));
            return Task.FromResult<string?>(null);
        });
        _source.Push(TestFeatures.Catalog(TestFeatures.Remote("Fast", new SelectorBehaviour(1),
            interval: TimeSpan.FromMilliseconds(200))));

        var delay = await Create().PollOnceAsync(CancellationToken.None);

        delay.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task PollOnceAsync_RemovedThenReaddedFeature_IsFetchedAgain()
    {
        var coordinator = Create();
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests();

        _source.Push(TestFeatures.Catalog(TestFeatures.Local("Once", new SelectorBehaviour(1))));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBeEmpty();

        _source.Push(TestFeatures.Catalog(TestFeatures.Remote("Once", new SelectorBehaviour(1), polling: false)));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBe(["Once"]);
    }

    [Fact]
    public async Task PollOnceAsync_PollingEnabledByReload_StartsPolling()
    {
        var coordinator = Create();
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests();

        _source.Push(TestFeatures.Catalog(TestFeatures.Remote("Once", new SelectorBehaviour(1), polling: true,
            interval: TimeSpan.FromSeconds(1))));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBeEmpty(); // next refresh stays planned with the interval known at the last fetch (30s)

        _time.Advance(TimeSpan.FromSeconds(30));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBe(["Once"]);

        _time.Advance(TimeSpan.FromSeconds(1));
        await coordinator.PollOnceAsync(CancellationToken.None);
        TakeRequests().ShouldBe(["Once"]); // now on the reloaded 1s interval
    }

    [Fact]
    public async Task RunAsync_AlreadyCancelled_ReturnsImmediately()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Create().RunAsync(cts.Token);

        _provider.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_CancelledWhileWaiting_StopsGracefully()
    {
        using var cts = new CancellationTokenSource();
        var coordinator = Create();

        var running = coordinator.RunAsync(cts.Token);
        await cts.CancelAsync();
        await running;

        TakeRequests().ShouldBe(["Fast", "Once", "Slow"]);
    }

    [Fact]
    public async Task RunAsync_LoopsAfterDelay()
    {
        using var cts = new CancellationTokenSource();
        var coordinator = Create();

        var running = coordinator.RunAsync(cts.Token);
        TakeRequests();

        _time.Advance(TimeSpan.FromMilliseconds(200));
        for (var i = 0; i < 100 && _provider.Requests.IsEmpty; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await cts.CancelAsync();
        await running;
        TakeRequests().ShouldBe(["Fast"]);
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        var refresh = new RefreshRemoteValue([], Substitute.For<IRemoteValueParser>(), _store,
            new RemoteFreshnessTracker(_time), new RecordingDiagnostics(), _time);

        var expiry = new FeatureExpiryMonitor(_diagnostics);

        Should.Throw<ArgumentNullException>(() => new RemotePollingCoordinator(null!, refresh, _time, expiry, _random));
        Should.Throw<ArgumentNullException>(() => new RemotePollingCoordinator(_store, null!, _time, expiry, _random));
        Should.Throw<ArgumentNullException>(() =>
            new RemotePollingCoordinator(_store, refresh, null!, expiry, _random));
        Should.Throw<ArgumentNullException>(() => new RemotePollingCoordinator(_store, refresh, _time, null!, _random));
        Should.Throw<ArgumentNullException>(() => new RemotePollingCoordinator(_store, refresh, _time, expiry, null!));
    }

    [Fact]
    public async Task PollOnceAsync_ReportsFeaturesThatExpired()
    {
        var expiry = new FeatureExpiry(UtcInstant.Parse("2026-12-04T00:00:10Z", "ExpiresOn"), new SelectorBehaviour(0));
        _source.Push(TestFeatures.Catalog(
            new Feature(new FeatureName("Old"), FeatureType.Selector, new SelectorBehaviour(1), null, null,
                FeatureSettings.Default, expiry: expiry)));
        var coordinator = Create();

        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        _diagnostics.Expirations.ShouldBeEmpty();

        _time.Advance(TimeSpan.FromSeconds(10));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);

        _diagnostics.Expirations.ShouldHaveSingleItem().Feature.ShouldBe("Old");
    }

    [Fact]
    public async Task PollOnceAsync_DropsExpiredLastKnownGoodValues()
    {
        var name = new FeatureName("Kept");
        _source.Push(TestFeatures.Catalog(
            TestFeatures.Remote("Kept", new SelectorBehaviour(1), interval: TimeSpan.FromHours(1),
                lastKnownGoodMaxAge: TimeSpan.FromSeconds(30))));
        var coordinator = Create();
        await coordinator.PollOnceAsync(TestContext.Current
            .CancellationToken); // first fetch, then nothing is due for an hour

        _store.ApplyRemote(name, new SelectorBehaviour(2), _time.GetUtcNow());
        _store.KeepLastKnownGood(name, _time.GetUtcNow(), TimeSpan.FromSeconds(30)).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromSeconds(31));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);

        _store.TryGetRemote(name, out _).ShouldBeFalse();
        TakeRequests().ShouldBe(["Kept"]); // only the first fetch: the value was dropped by the cycle, not by a refresh
    }

    [Fact]
    public async Task PollOnceAsync_Jitter_ShortensTheNextWait()
    {
        _random.NextDouble().Returns(0.5);
        var coordinator = Create();

        var delay = await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);

        delay.ShouldBe(TimeSpan.FromMilliseconds(190)); // Fast: 200 ms shortened by 10% x 0.5
    }

    [Fact]
    public async Task PollOnceAsync_ConsecutiveFailures_BackOffThenRecover()
    {
        var fail = true;
        _provider = new StubValueProvider("Stub",
            (_, _) => fail
                ? Task.FromException<string?>(new HttpRequestException("500"))
                : Task.FromResult<string?>(null));
        _source.Push(TestFeatures.Catalog(TestFeatures.Remote("Fast", new SelectorBehaviour(1),
            interval: TimeSpan.FromSeconds(10))));
        var coordinator = Create();

        (await coordinator.PollOnceAsync(TestContext.Current.CancellationToken)).ShouldBe(RemotePollingCoordinator
            .MaxIdleDelay);
        _time.Advance(TimeSpan.FromSeconds(10));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        TakeRequests().ShouldBe(["Fast"], "after 1 failure the next refresh waits 20 s, not 10 s");

        _time.Advance(TimeSpan.FromSeconds(10));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        TakeRequests().ShouldBe(["Fast"], "20 s after the first failure");

        _time.Advance(TimeSpan.FromSeconds(39));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        TakeRequests().ShouldBeEmpty("after 2 failures the wait is 40 s");

        fail = false;
        _time.Advance(TimeSpan.FromSeconds(1));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromSeconds(10));
        await coordinator.PollOnceAsync(TestContext.Current.CancellationToken);
        TakeRequests().ShouldBe(["Fast", "Fast"], "a success restores the 10 s interval");
    }
}
