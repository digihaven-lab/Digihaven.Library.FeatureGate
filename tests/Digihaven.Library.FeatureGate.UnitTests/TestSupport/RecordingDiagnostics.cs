using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

internal sealed class RecordingDiagnostics : IFeatureGateDiagnostics
{
    private int _completedFetches;
    public ConcurrentQueue<(string Feature, string Source, bool HasValue)> Successes { get; } = new();

    public ConcurrentQueue<(string Feature, string Source, Exception Exception, DateTimeOffset? LastKnownGoodFetchedAt)>
        Failures { get; } = new();

    /// <summary>Fetch scopes disposed so far.</summary>
    public int CompletedFetches => _completedFetches;

    public ConcurrentQueue<(string Feature, FeatureType Type, string? Variant)> Evaluations { get; } = new();

    public ConcurrentQueue<Exception> RejectedReloads { get; } = new();

    public ConcurrentQueue<(string Feature, DateTimeOffset ExpiresOn)> Expirations { get; } = new();

    public ConcurrentQueue<Exception> HandlerFailures { get; } = new();

    public bool TracksEvaluations { get; set; }

    public IRemoteFetchScope BeginRemoteFetch(FeatureName feature, string source)
    {
        return new Scope(this, feature.Value, source);
    }

    public void FeatureEvaluated(FeatureName feature, FeatureType type, string? variant)
    {
        Evaluations.Enqueue((feature.Value, type, variant));
    }

    public void CatalogReloadRejected(Exception exception)
    {
        RejectedReloads.Enqueue(exception);
    }

    public void FeatureExpired(FeatureName feature, DateTimeOffset expiresOn)
    {
        Expirations.Enqueue((feature.Value, expiresOn));
    }

    public void ChangedHandlerFailed(Exception exception)
    {
        HandlerFailures.Enqueue(exception);
    }

    private sealed class Scope(RecordingDiagnostics owner, string feature, string source) : IRemoteFetchScope
    {
        public void Succeeded(bool hasValue)
        {
            owner.Successes.Enqueue((feature, source, hasValue));
        }

        public void Failed(Exception exception, DateTimeOffset? lastKnownGoodFetchedAt)
        {
            owner.Failures.Enqueue((feature, source, exception, lastKnownGoodFetchedAt));
        }

        public void Dispose()
        {
            Interlocked.Increment(ref owner._completedFetches);
        }
    }
}
