using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Digihaven.Library.FeatureGate.IntegrationTests.HealthChecks;

/// <summary>The FeatureGate health check, registered from appsettings and queried through HealthCheckService.</summary>
public sealed class RemoteFreshnessHealthCheckTests : IAsyncLifetime
{
    private FakeRemoteServer _server = null!;

    public async ValueTask InitializeAsync()
    {
        _server = await FakeRemoteServer.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
    }

    private static Dictionary<string, string?> Config(string healthCheckEnabled)
    {
        return new Dictionary<string, string?>
        {
            ["FeatureGate:Settings:Http:BaseUrl"] = FakeRemoteServer.BaseUrl,
            ["FeatureGate:Settings:Polling:Enabled"] = "true",
            ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
            ["FeatureGate:Settings:HealthCheck:Enabled"] = healthCheckEnabled,
            ["FeatureGate:Settings:HealthCheck:MaxStaleness"] = "00:00:00.400",
            ["FeatureGate:Features:Search:Type"] = "Selector",
            ["FeatureGate:Features:Search:Value"] = "1",
            ["FeatureGate:Features:Search:Remote:Source"] = "Http",
            ["FeatureGate:Features:Search:Remote:Key"] = "search"
        };
    }

    private static Task<HealthReport> CheckAsync(IHost host)
    {
        return host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync();
    }

    [Fact]
    public async Task FreshRemoteValues_AreHealthy()
    {
        _server.Respond("search", "2");
        using var host = await FeatureGateHost.StartAsync(Config("true"), _server);
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "first fetch");

        var report = await CheckAsync(host);

        report.Entries["FeatureGate"].Status.ShouldBe(HealthStatus.Healthy);
        report.Entries["FeatureGate"].Data.ShouldContainKey("Search");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FailingRemote_IsDegradedNotUnhealthy()
    {
        _server.Fail("search", 500);
        using var host = await FeatureGateHost.StartAsync(Config("true"), _server);

        await Task.Delay(TimeSpan.FromMilliseconds(600), TestContext.Current.CancellationToken);
        var report = await CheckAsync(host);

        report.Status.ShouldBe(HealthStatus.Degraded);
        report.Entries["FeatureGate"].Description!.ShouldContain("Search");
        host.Gate().GetSelector("Search").ShouldBe(1);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task HealthCheckNotEnabled_IsNotRegistered()
    {
        _server.Respond("search", "2");
        using var host =
            await FeatureGateHost.StartAsync(Config("false"), _server, services => services.AddHealthChecks());

        var report = await CheckAsync(host);

        report.Entries.ShouldNotContainKey("FeatureGate");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
