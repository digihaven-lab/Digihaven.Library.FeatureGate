using Digihaven.Library.FeatureGate.Adapters.Driving.Hosting;
using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driving.Hosting;

public class PollingBackgroundServiceTests
{
    [Fact]
    public async Task StartAsync_RunsCoordinatorUntilStopped()
    {
        var time = new FakeTimeProvider();
        using var store =
            new FeatureSnapshotStore(
                new StubCatalogSource(TestFeatures.Catalog(TestFeatures.Remote("A", new SelectorBehaviour(1)))));
        var fetched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider = new StubValueProvider("Stub", (_, _) =>
        {
            fetched.TrySetResult();
            return Task.FromResult<string?>(null);
        });
        var refresh = new RefreshRemoteValue([provider], Substitute.For<IRemoteValueParser>(), store,
            new RemoteFreshnessTracker(time), new RecordingDiagnostics(), time);
        using var service = new PollingBackgroundService(Substitute.For<IFeatureGate>(),
            new RemotePollingCoordinator(store, refresh, time, new FeatureExpiryMonitor(new RecordingDiagnostics()),
                Substitute.For<IRandomSource>()));

        await service.StartAsync(CancellationToken.None);
        // Since .NET 10, StartAsync returns before ExecuteAsync runs (it is started on the thread pool): wait for the first fetch.
        await fetched.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await service.StopAsync(CancellationToken.None);

        provider.Requests.ShouldHaveSingleItem().FeatureName.ShouldBe("A");
        service.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        var time = new FakeTimeProvider();
        using var store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog()));
        var refresh = new RefreshRemoteValue([], Substitute.For<IRemoteValueParser>(), store,
            new RemoteFreshnessTracker(time), new RecordingDiagnostics(), time);

        Should.Throw<ArgumentNullException>(() => new PollingBackgroundService(null!,
            new RemotePollingCoordinator(store, refresh, time, new FeatureExpiryMonitor(new RecordingDiagnostics()),
                Substitute.For<IRandomSource>())));
        Should.Throw<ArgumentNullException>(() => new PollingBackgroundService(Substitute.For<IFeatureGate>(), null!));
    }
}
