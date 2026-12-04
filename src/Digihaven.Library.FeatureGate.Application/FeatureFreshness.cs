using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>Freshness of one remote feature, as seen by the health check.</summary>
internal sealed class FeatureFreshness
{
    public FeatureFreshness(FeatureName name, DateTimeOffset? lastSuccess, bool isStale)
    {
        Name = name;
        LastSuccess = lastSuccess;
        IsStale = isStale;
    }

    public FeatureName Name { get; }

    public DateTimeOffset? LastSuccess { get; }

    public bool IsStale { get; }
}
