using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Microsoft.Extensions.Hosting;

namespace Digihaven.Library.FeatureGate.Adapters.Driving.Hosting;

/// <summary>
///     Runs remote polling inside the host. Depending on <see cref="IFeatureGate" /> makes an invalid
///     configuration fail when the host starts rather than on first use.
/// </summary>
internal sealed class PollingBackgroundService : BackgroundService
{
    private readonly RemotePollingCoordinator _coordinator;

    public PollingBackgroundService(IFeatureGate featureGate, RemotePollingCoordinator coordinator)
    {
        ArgumentNullException.ThrowIfNull(featureGate);
        ArgumentNullException.ThrowIfNull(coordinator);

        _coordinator = coordinator;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return _coordinator.RunAsync(stoppingToken);
    }
}
