using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>
///     Decides which remote features to refresh and when. Every remote feature is fetched once at start;
///     after that, only features whose effective <c>Polling:Enabled</c> is true are refreshed, each on its own interval,
///     shortened by a random jitter and lengthened (backoff) after consecutive failures.
///     The catalog is re-read on every cycle, so hot-reloaded settings apply without restart.
///     Each cycle also reports the features that expired since the previous one, and drops the last known good remote
///     values
///     that are older than their <c>Fallback:LastKnownGoodMaxAge</c>.
/// </summary>
internal sealed class RemotePollingCoordinator
{
    /// <summary>Longest wait between two cycles, so that reloaded settings are picked up quickly.</summary>
    public static readonly TimeSpan MaxIdleDelay = TimeSpan.FromSeconds(1);

    private readonly Dictionary<FeatureName, int> _consecutiveFailures = [];
    private readonly FeatureExpiryMonitor _expiry;

    private readonly Dictionary<FeatureName, DateTimeOffset> _nextDue = [];
    private readonly IRandomSource _random;
    private readonly RefreshRemoteValue _refresh;
    private readonly FeatureSnapshotStore _store;
    private readonly TimeProvider _time;

    public RemotePollingCoordinator(
        FeatureSnapshotStore store,
        RefreshRemoteValue refresh,
        TimeProvider time,
        FeatureExpiryMonitor expiry,
        IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(expiry);
        ArgumentNullException.ThrowIfNull(random);

        _store = store;
        _refresh = refresh;
        _time = time;
        _expiry = expiry;
        _random = random;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var delay = await PollOnceAsync(cancellationToken).ConfigureAwait(false);
                await Task.Delay(delay, _time, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    /// <summary>Refreshes every due feature and returns how long to wait before the next cycle.</summary>
    public async Task<TimeSpan> PollOnceAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var catalog = _store.Current;
        _expiry.ObserveAll(catalog, now);
        _store.ExpireLastKnownGood(now);
        var remoteFeatures = catalog.Features.Where(f => f.IsRemote).ToList();

        foreach (var gone in _nextDue.Keys.Where(name => remoteFeatures.All(f => !f.Name.Equals(name))).ToList())
        {
            _nextDue.Remove(gone);
            _consecutiveFailures.Remove(gone);
        }

        var due = remoteFeatures.Where(f => IsDue(f, now)).ToList();
        var succeeded = await Task.WhenAll(due.Select(f => _refresh.ExecuteAsync(f, cancellationToken)))
            .ConfigureAwait(false);

        for (var i = 0; i < due.Count; i++)
        {
            var name = due[i].Name;
            var failures = succeeded[i] ? 0 : _consecutiveFailures.GetValueOrDefault(name) + 1;
            _consecutiveFailures[name] = failures;
            _nextDue[name] = now + due[i].Settings.Polling.NextDelay(failures, _random.NextDouble());
        }

        return ComputeDelay(remoteFeatures);
    }

    private bool IsDue(Feature feature, DateTimeOffset now)
    {
        return !_nextDue.TryGetValue(feature.Name, out var next) || (feature.Settings.Polling.Enabled && next <= now);
    }

    private TimeSpan ComputeDelay(IEnumerable<Feature> remoteFeatures)
    {
        var now = _time.GetUtcNow();
        var delay = MaxIdleDelay;

        foreach (var feature in remoteFeatures.Where(f => f.Settings.Polling.Enabled))
        {
            var untilDue = _nextDue[feature.Name] - now;
            if (untilDue < delay)
            {
                delay = untilDue;
            }
        }

        return delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
    }
}
