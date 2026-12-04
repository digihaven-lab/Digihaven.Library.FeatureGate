using System.Globalization;
using Digihaven.Library.FeatureGate.Application;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Digihaven.Library.FeatureGate.Adapters.Driving.HealthChecks;

/// <summary>
///     Degraded when a remote feature with <c>HealthCheck:Enabled</c> has not refreshed within its MaxStaleness.
///     Never Unhealthy: the last good remote value or the appsettings value keeps being served.
/// </summary>
internal sealed class RemoteFreshnessHealthCheck : IHealthCheck
{
    public const string Name = "FeatureGate";

    private readonly FeatureSnapshotStore _store;
    private readonly RemoteFreshnessTracker _tracker;

    public RemoteFreshnessHealthCheck(FeatureSnapshotStore store, RemoteFreshnessTracker tracker)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(tracker);

        _store = store;
        _tracker = tracker;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var report = _tracker.Evaluate(_store.Current);

        var data = report.ToDictionary(
            f => f.Name.Value,
            f => (object)(f.LastSuccess?.ToString("O", CultureInfo.InvariantCulture) ?? "never"));

        var stale = report.Where(f => f.IsStale).Select(f => f.Name.Value).ToList();

        return Task.FromResult(stale.Count == 0
            ? HealthCheckResult.Healthy("Remote feature values are fresh.", data)
            : HealthCheckResult.Degraded(
                $"Remote feature values are stale: {string.Join(", ", stale)}. The last good remote values or the appsettings values are served.",
                data: data));
    }
}
