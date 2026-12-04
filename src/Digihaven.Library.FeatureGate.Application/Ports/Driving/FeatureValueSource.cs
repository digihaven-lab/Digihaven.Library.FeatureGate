namespace Digihaven.Library.FeatureGate.Application.Ports.Driving;

/// <summary>Where the value a feature returns right now comes from.</summary>
public enum FeatureValueSource
{
    /// <summary>The value declared in appsettings (no remote value, or the feature isn't remote).</summary>
    Appsettings,

    /// <summary>A remote value, from the latest successful refresh.</summary>
    Remote,

    /// <summary>The last good remote value, kept after failed refreshes (<c>Fallback:LastKnownGoodMaxAge</c>).</summary>
    LastKnownGood,

    /// <summary>The <c>ExpiredValue</c>: the feature is past its <c>ExpiresOn</c> date.</summary>
    Expired
}
