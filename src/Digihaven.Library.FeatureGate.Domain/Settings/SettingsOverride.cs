namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>All settings set at one level: the global <c>FeatureGate:Settings</c> or a feature's <c>Settings</c>.</summary>
internal sealed class SettingsOverride
{
    public SettingsOverride(
        PollingOverride? polling,
        HealthCheckOverride? healthCheck,
        HttpOverride? http,
        DatabaseOverride? database = null,
        FallbackOverride? fallback = null)
    {
        Polling = polling;
        HealthCheck = healthCheck;
        Http = http;
        Database = database;
        Fallback = fallback;
    }

    public PollingOverride? Polling { get; }

    public HealthCheckOverride? HealthCheck { get; }

    public HttpOverride? Http { get; }

    public DatabaseOverride? Database { get; }

    public FallbackOverride? Fallback { get; }
}
