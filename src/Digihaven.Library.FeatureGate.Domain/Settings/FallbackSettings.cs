using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>
///     What a remote feature serves when a refresh fails. Without <see cref="LastKnownGoodMaxAge" /> (the default), the
///     remote
///     value is dropped and the appsettings value applies. With it, the last good remote value is kept for up to that age
///     (counted from when it was received), then the appsettings value applies.
/// </summary>
internal sealed record FallbackSettings
{
    public FallbackSettings(TimeSpan? lastKnownGoodMaxAge)
    {
        if (lastKnownGoodMaxAge <= TimeSpan.Zero)
        {
            throw new InvalidFeatureDefinitionException(
                $"'Fallback:LastKnownGoodMaxAge' must be greater than zero, got {lastKnownGoodMaxAge}.");
        }

        LastKnownGoodMaxAge = lastKnownGoodMaxAge;
    }

    public static FallbackSettings Default { get; } = new(lastKnownGoodMaxAge: null);

    /// <summary>How long the last good remote value is kept after a failed refresh, or null to drop it at once.</summary>
    public TimeSpan? LastKnownGoodMaxAge { get; }

    public FallbackSettings Apply(FallbackOverride? overrides)
    {
        return overrides is null ? this : new FallbackSettings(overrides.LastKnownGoodMaxAge ?? LastKnownGoodMaxAge);
    }
}
