using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Effective health check settings of a remote feature.</summary>
internal sealed record HealthCheckSettings
{
    public HealthCheckSettings(bool enabled, TimeSpan maxStaleness)
    {
        if (maxStaleness <= TimeSpan.Zero)
        {
            throw new InvalidFeatureDefinitionException(
                $"'HealthCheck:MaxStaleness' must be greater than zero, got {maxStaleness}.");
        }

        Enabled = enabled;
        MaxStaleness = maxStaleness;
    }

    public static HealthCheckSettings Default { get; } = new(false, TimeSpan.FromMinutes(5));

    public bool Enabled { get; }

    public TimeSpan MaxStaleness { get; }

    public HealthCheckSettings Apply(HealthCheckOverride? overrides)
    {
        return overrides is null
            ? this
            : new HealthCheckSettings(overrides.Enabled ?? Enabled, overrides.MaxStaleness ?? MaxStaleness);
    }
}
