namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Health check properties set at one level (global or feature). Null means "not set here".</summary>
internal sealed class HealthCheckOverride
{
    public HealthCheckOverride(bool? enabled, TimeSpan? maxStaleness)
    {
        Enabled = enabled;
        MaxStaleness = maxStaleness;
    }

    public bool? Enabled { get; }

    public TimeSpan? MaxStaleness { get; }
}
