using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>
///     Remembers the last successful refresh of each remote feature (and the last failure since then), and evaluates
///     staleness.
/// </summary>
internal sealed class RemoteFreshnessTracker
{
    private readonly ConcurrentDictionary<FeatureName, RefreshFailure> _lastFailure = new();
    private readonly ConcurrentDictionary<FeatureName, DateTimeOffset> _lastSuccess = new();
    private readonly DateTimeOffset _startedAt;
    private readonly TimeProvider _time;

    public RemoteFreshnessTracker(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);

        _time = time;
        _startedAt = time.GetUtcNow();
    }

    public void RecordSuccess(FeatureName name)
    {
        _lastSuccess[name] = _time.GetUtcNow();
        _lastFailure.TryRemove(name, out _);
    }

    public void RecordFailure(FeatureName name, string message)
    {
        _lastFailure[name] = new RefreshFailure(_time.GetUtcNow(), message);
    }

    public DateTimeOffset? GetLastSuccess(FeatureName name)
    {
        return _lastSuccess.TryGetValue(name, out var instant) ? instant : null;
    }

    /// <summary>The last failure since the last success, or null.</summary>
    public RefreshFailure? GetLastFailure(FeatureName name)
    {
        return _lastFailure.TryGetValue(name, out var failure) ? failure : null;
    }

    /// <summary>
    ///     Evaluates the remote features whose health check is enabled.
    ///     A polled feature is stale when its last success (or the start, if it never succeeded) is older than MaxStaleness.
    ///     A feature fetched only once (polling disabled) is stale when it never succeeded after MaxStaleness.
    /// </summary>
    public IReadOnlyList<FeatureFreshness> Evaluate(FeatureCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var now = _time.GetUtcNow();

        return
        [
            .. catalog.Features
                .Where(f => f.IsRemote && f.Settings.HealthCheck.Enabled)
                .OrderBy(f => f.Name.Value, StringComparer.OrdinalIgnoreCase)
                .Select(f =>
                {
                    var lastSuccess = GetLastSuccess(f.Name);
                    var maxStaleness = f.Settings.HealthCheck.MaxStaleness;
                    var isStale = f.Settings.Polling.Enabled
                        ? now - (lastSuccess ?? _startedAt) > maxStaleness
                        : lastSuccess is null && now - _startedAt > maxStaleness;
                    return new FeatureFreshness(f.Name, lastSuccess, isStale);
                })
        ];
    }
}
