namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Fallback properties set at one level (global or feature). Null means "not set here".</summary>
internal sealed class FallbackOverride
{
    public FallbackOverride(TimeSpan? lastKnownGoodMaxAge)
    {
        LastKnownGoodMaxAge = lastKnownGoodMaxAge;
    }

    public TimeSpan? LastKnownGoodMaxAge { get; }
}
