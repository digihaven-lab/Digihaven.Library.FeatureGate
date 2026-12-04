using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Digihaven.Library.FeatureGate.IntegrationTests.RemoteDatabase;

/// <summary>The built-in Database provider against a real SQLite database, with fallback to appsettings.</summary>
public sealed class DatabaseRemoteOverrideTests : IDisposable
{
    private readonly SqliteFeatureStore _database = SqliteFeatureStore.Create();

    public void Dispose()
    {
        _database.Dispose();
    }

    private Dictionary<string, string?> Config()
    {
        return new Dictionary<string, string?>
        {
            ["ConnectionStrings:FeatureGate"] = _database.ConnectionString,
            ["FeatureGate:Settings:Database:ConnectionStringName"] = "FeatureGate",
            ["FeatureGate:Settings:Polling:Enabled"] = "true",
            ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
            ["FeatureGate:Settings:HealthCheck:Enabled"] = "true",
            ["FeatureGate:Settings:HealthCheck:MaxStaleness"] = "00:00:00.400",
            ["FeatureGate:Features:Search:Type"] = "Selector",
            ["FeatureGate:Features:Search:Value"] = "1",
            ["FeatureGate:Features:Search:Remote:Source"] = "Database",
            ["FeatureGate:Features:Search:Remote:Key"] = "search-version",
            ["FeatureGate:Features:Theme:Type"] = "StringSelector",
            ["FeatureGate:Features:Theme:Value"] = "light",
            ["FeatureGate:Features:Theme:Remote:Source"] = "Database",
            ["FeatureGate:Features:Theme:Remote:Key"] = "theme"
        };
    }

    private Task<IHost> StartAsync(Dictionary<string, string?>? config = null)
    {
        return FeatureGateHost.StartAsync(config ?? Config(),
            featureGateBuilder: b => b.AddDatabaseProvider(SqliteFactory.Instance));
    }

    [Fact]
    public async Task Success_DatabaseValueOverridesAppSettings_AndPollingPicksUpUpdates()
    {
        _database.Set("search-version", "2");
        _database.Set("theme", "\"dark\"");
        using var host = await StartAsync();

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "the database value is applied");
        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "dark",
            "each feature has its own row");

        _database.Set("search-version", "3");

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 3, "polling picks up the UPDATE");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task MissingRow_UsesAppSettings()
    {
        _database.Set("search-version", "2");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the database value is applied first");

        _database.Delete("search-version");

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1, "no row means no remote value");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InvalidJson_FallsBackToAppSettings()
    {
        _database.Set("search-version", "2");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the database value is applied first");

        _database.Set("search-version", "\"two\"");

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1,
            "an invalid value falls back to appsettings");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task BrokenDatabase_FallsBackToAppSettings_AndHealthCheckIsDegraded()
    {
        _database.Set("search-version", "2");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the database value is applied first");
        var health = host.Services.GetRequiredService<HealthCheckService>();
        (await health.CheckHealthAsync(TestContext.Current.CancellationToken)).Status.ShouldBe(HealthStatus.Healthy);

        _database.Drop();

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1,
            "a failing query falls back to appsettings");
        await Task.Delay(TimeSpan.FromMilliseconds(600), TestContext.Current.CancellationToken);
        (await health.CheckHealthAsync(TestContext.Current.CancellationToken)).Status.ShouldBe(HealthStatus.Degraded);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InlineConnectionStringOnTheFeature_WinsOverTheGlobalConnectionStringName()
    {
        using var other = SqliteFeatureStore.Create();
        other.Set("theme", "\"blue\"");
        _database.Set("theme", "\"dark\"");
        var config = Config();
        config["FeatureGate:Features:Theme:Settings:Database:ConnectionString"] = other.ConnectionString;
        using var host = await StartAsync(config);

        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "blue",
            "the feature connection is used");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task HostStart_WithoutAddDatabaseProvider_FailsFast()
    {
        using var host = FeatureGateHost.Build(c => c.AddInMemoryCollection(Config()));

        var exception = await Should.ThrowAsync<InvalidFeatureDefinitionException>(() => host.StartAsync());

        exception.Message.ShouldContain("'Remote:Source' 'Database' has no registered provider");
    }

    [Fact]
    public async Task HostStart_UnknownConnectionStringName_FailsFast()
    {
        var config = Config();
        config.Remove("ConnectionStrings:FeatureGate");
        using var host = FeatureGateHost.Build(
            c => c.AddInMemoryCollection(config),
            featureGateBuilder: b => b.AddDatabaseProvider(SqliteFactory.Instance));

        var exception = await Should.ThrowAsync<InvalidFeatureDefinitionException>(() => host.StartAsync());

        exception.Message.ShouldContain(
            "'Database:ConnectionStringName' 'FeatureGate' is not found in 'ConnectionStrings'");
    }
}
