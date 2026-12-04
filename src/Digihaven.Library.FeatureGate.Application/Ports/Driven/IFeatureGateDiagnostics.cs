using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>Reports what happens inside the feature gate (implemented with logs, metrics and traces by an adapter).</summary>
internal interface IFeatureGateDiagnostics
{
    /// <summary>
    ///     True when evaluations are observed (a metrics listener is attached); callers skip
    ///     <see cref="FeatureEvaluated" /> otherwise.
    /// </summary>
    bool TracksEvaluations { get; }

    /// <summary>
    ///     Starts observing one remote fetch (duration, trace). Complete it with <see cref="IRemoteFetchScope.Succeeded" /> or
    ///     <see cref="IRemoteFetchScope.Failed" />, then dispose it.
    /// </summary>
    IRemoteFetchScope BeginRemoteFetch(FeatureName feature, string source);

    /// <summary>A feature was read.</summary>
    /// <param name="feature">The feature.</param>
    /// <param name="type">Its declared type.</param>
    /// <param name="variant">The returned value for boolean and integer results; null for strings (unbounded values).</param>
    void FeatureEvaluated(FeatureName feature, FeatureType type, string? variant);

    void CatalogReloadRejected(Exception exception);

    /// <summary>
    ///     A feature passed its <c>ExpiresOn</c> date: its <c>ExpiredValue</c> is returned from now on. Reported once per
    ///     expiry date.
    /// </summary>
    void FeatureExpired(FeatureName feature, DateTimeOffset expiresOn);

    /// <summary>A handler of <c>IFeatureGate.Changed</c> threw. The other handlers still ran.</summary>
    void ChangedHandlerFailed(Exception exception);
}

/// <summary>One remote fetch being observed (see <see cref="IFeatureGateDiagnostics.BeginRemoteFetch" />).</summary>
internal interface IRemoteFetchScope : IDisposable
{
    /// <summary>
    ///     The fetch succeeded; <paramref name="hasValue" /> is false when the source had no value ("no value", e.g. HTTP
    ///     404).
    /// </summary>
    void Succeeded(bool hasValue);

    /// <summary>The fetch failed.</summary>
    /// <param name="exception">The failure.</param>
    /// <param name="lastKnownGoodFetchedAt">
    ///     When the last good remote value, kept instead of the appsettings value, was received; null when the appsettings
    ///     value applies.
    /// </param>
    void Failed(Exception exception, DateTimeOffset? lastKnownGoodFetchedAt);
}
