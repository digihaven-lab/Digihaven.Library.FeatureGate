using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>
///     Reports each feature expiry once, whichever comes first: a read of the expired feature or the polling tick.
///     A new <c>ExpiresOn</c> date (hot reload) is reported again.
/// </summary>
internal sealed class FeatureExpiryMonitor
{
    private readonly IFeatureGateDiagnostics _diagnostics;
    private readonly ConcurrentDictionary<(FeatureName Name, DateTimeOffset ExpiresOn), byte> _reported = new();

    public FeatureExpiryMonitor(IFeatureGateDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        _diagnostics = diagnostics;
    }

    /// <summary>Raised once per newly reported expiry, on the thread that detected it.</summary>
    public event Action<FeatureName>? Expired;

    /// <summary>Reports <paramref name="feature" /> if it is expired at <paramref name="now" /> and wasn't reported yet.</summary>
    /// <returns>True when this call reported the expiry.</returns>
    public bool Observe(Feature feature, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(feature);

        if (feature.Expiry is not { } expiry || !expiry.IsExpiredAt(now) ||
            !_reported.TryAdd((feature.Name, expiry.ExpiresOn.Value), 0))
        {
            return false;
        }

        _diagnostics.FeatureExpired(feature.Name, expiry.ExpiresOn.Value);
        Expired?.Invoke(feature.Name);
        return true;
    }

    /// <summary>Reports every feature of <paramref name="catalog" /> that expired since the last call.</summary>
    /// <returns>The names of the features reported by this call.</returns>
    public IReadOnlyList<FeatureName> ObserveAll(FeatureCatalog catalog, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return [.. catalog.Features.Where(f => Observe(f, now)).Select(f => f.Name)];
    }
}
