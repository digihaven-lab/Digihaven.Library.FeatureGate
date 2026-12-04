using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.Domain.Features;

/// <summary>
///     When a feature expires (<c>ExpiresOn</c>) and what it returns from then on (<c>ExpiredValue</c>).
///     An expired feature ignores its appsettings and remote values: it returns <see cref="ExpiredBehaviour" />.
/// </summary>
internal sealed record FeatureExpiry
{
    public FeatureExpiry(UtcInstant expiresOn, IFeatureBehaviour expiredBehaviour)
    {
        ArgumentNullException.ThrowIfNull(expiresOn);
        ArgumentNullException.ThrowIfNull(expiredBehaviour);

        ExpiresOn = expiresOn;
        ExpiredBehaviour = expiredBehaviour;
    }

    /// <summary>The first instant at which the feature is expired.</summary>
    public UtcInstant ExpiresOn { get; }

    /// <summary>A fixed behaviour (Boolean, Selector or StringSelector) returning the <c>ExpiredValue</c>.</summary>
    public IFeatureBehaviour ExpiredBehaviour { get; }

    public bool IsExpiredAt(DateTimeOffset instant)
    {
        return instant >= ExpiresOn.Value;
    }
}
