namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>
///     Effective settings of a feature. Resolution is by priority, property by property:
///     <c>FeatureSettings.Default.Apply(global).Apply(feature)</c>. Nothing is cumulative.
/// </summary>
internal sealed record FeatureSettings
{
    public FeatureSettings(
        PollingSettings polling,
        HealthCheckSettings healthCheck,
        HttpSettings http,
        DatabaseSettings database,
        FallbackSettings? fallback = null)
    {
        ArgumentNullException.ThrowIfNull(polling);
        ArgumentNullException.ThrowIfNull(healthCheck);
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(database);

        Polling = polling;
        HealthCheck = healthCheck;
        Http = http;
        Database = database;
        Fallback = fallback ?? FallbackSettings.Default;
    }

    public static FeatureSettings Default { get; } =
        new(PollingSettings.Default, HealthCheckSettings.Default, HttpSettings.Default, DatabaseSettings.Default);

    public PollingSettings Polling { get; }

    public HealthCheckSettings HealthCheck { get; }

    public HttpSettings Http { get; }

    public DatabaseSettings Database { get; }

    public FallbackSettings Fallback { get; }

    public FeatureSettings Apply(SettingsOverride? overrides)
    {
        return overrides is null
            ? this
            : new FeatureSettings(
                Polling.Apply(overrides.Polling),
                HealthCheck.Apply(overrides.HealthCheck),
                Http.Apply(overrides.Http),
                Database.Apply(overrides.Database),
                Fallback.Apply(overrides.Fallback));
    }
}
