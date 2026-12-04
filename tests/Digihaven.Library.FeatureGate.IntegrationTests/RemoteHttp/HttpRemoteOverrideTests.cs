using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Hosting;

namespace Digihaven.Library.FeatureGate.IntegrationTests.RemoteHttp;

/// <summary>The built-in Http provider against a real in-process HTTP server, with fallback to appsettings.</summary>
public sealed class HttpRemoteOverrideTests : IAsyncLifetime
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

    private static Dictionary<string, string?> Config(string timeout = "00:00:02")
    {
        return new Dictionary<string, string?>
        {
            ["FeatureGate:Settings:Http:BaseUrl"] = FakeRemoteServer.BaseUrl,
            ["FeatureGate:Settings:Polling:Enabled"] = "true",
            ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
            ["FeatureGate:Settings:Polling:Timeout"] = timeout,
            ["FeatureGate:Features:Search:Type"] = "Selector",
            ["FeatureGate:Features:Search:Value"] = "1",
            ["FeatureGate:Features:Search:Remote:Source"] = "Http",
            ["FeatureGate:Features:Search:Remote:Key"] = "search-version",
            ["FeatureGate:Features:Pricing:Type"] = "Ranged",
            ["FeatureGate:Features:Pricing:Value:0"] = "100",
            ["FeatureGate:Features:Pricing:Value:1"] = "0",
            ["FeatureGate:Features:Pricing:Remote:Source"] = "Http",
            ["FeatureGate:Features:Pricing:Remote:Key"] = "pricing",
            ["FeatureGate:Features:Campaign:Type"] = "ScheduledStringSelector",
            ["FeatureGate:Features:Campaign:Default"] = "none",
            ["FeatureGate:Features:Campaign:Remote:Source"] = "Http",
            ["FeatureGate:Features:Campaign:Remote:Key"] = "campaign"
        };
    }

    private async Task<IHost> StartAsync(Dictionary<string, string?>? config = null)
    {
        return await FeatureGateHost.StartAsync(config ?? Config(), _server);
    }

    [Fact]
    public async Task Success_RemoteValueOverridesAppSettings()
    {
        _server.Respond("search-version", "2");
        _server.Respond("pricing", "[0, 100]");
        _server.Respond("campaign", """{ "Default": "remote", "Schedule": [] }""");
        using var host = await StartAsync();

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote selector is applied");
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 2,
            "the remote weights are applied");
        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Campaign") == "remote",
            "the remote schedule is applied");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ServerError_FallsBackToAppSettings()
    {
        _server.Respond("search-version", "2");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote value is applied first");

        _server.Fail("search-version", 500);

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1,
            "a 500 falls back to appsettings");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task NotFound_UsesAppSettings()
    {
        _server.Respond("search-version", "2");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote value is applied first");

        _server.Forget("search-version");

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1, "a 404 means no remote value");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Timeout_FallsBackToAppSettings()
    {
        _server.Respond("search-version", "2");
        using var host = await StartAsync(Config("00:00:00.200"));
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote value is applied first");

        _server.Hang("search-version", TimeSpan.FromSeconds(5), "3");

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1,
            "a timeout falls back to appsettings");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("\"two\"")]
    [InlineData("[1, 2]")]
    public async Task MalformedOrInvalidPayload_FallsBackToAppSettings(string payload)
    {
        _server.Respond("search-version", "2");
        _server.Respond("pricing", "[0, 100]");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote value is applied first");

        _server.Respond("search-version", payload);
        _server.Respond("pricing", "[50, 20]"); // does not sum to 100

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1,
            "an invalid payload falls back to appsettings");
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 1,
            "invalid weights fall back to appsettings");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FeatureSettings_OverrideGlobalBaseUrl()
    {
        _server.Respond("search-version", "2");
        var config = Config();
        config["FeatureGate:Settings:Http:BaseUrl"] = "http://unreachable.test/nothing";
        config["FeatureGate:Features:Search:Settings:Http:BaseUrl"] = FakeRemoteServer.BaseUrl;
        using var host = await StartAsync(config);

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the feature BaseUrl wins over the global one");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ServerError_WithLastKnownGoodMaxAge_KeepsRemoteValueThenFallsBack()
    {
        var config = Config();
        config["FeatureGate:Features:Search:Settings:Fallback:LastKnownGoodMaxAge"] = "00:00:02";
        _server.Respond("search-version", "2");
        using var host = await StartAsync(config);
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote value is applied first");

        _server.Fail("search-version", 500);
        var hits = _server.Hits("search-version");
        await FeatureGateHost.Eventually(() => _server.Hits("search-version") >= hits + 2, "two refreshes fail");

        host.Gate().GetSelector("Search").ShouldBe(2, "the last good remote value is kept within its max age");
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 1,
            "after the max age, appsettings applies");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RemoteChange_RaisesChangedAndShowsInDetails()
    {
        _server.Respond("search-version", "2");
        using var host = await StartAsync();
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2,
            "the remote value is applied first");
        var changes = new ConcurrentQueue<string>();
        host.Gate().Changed += (_, args) =>
        {
            foreach (var name in args.Features)
            {
                changes.Enqueue(name);
            }
        };

        var details = host.Gate().GetDetails("Search");
        details.ValueSource.ShouldBe(FeatureValueSource.Remote);
        details.RemoteSource.ShouldBe("Http");
        details.RemoteKey.ShouldBe("search-version");
        details.LastSuccessfulRefresh.ShouldNotBeNull();

        _server.Respond("search-version", "3");

        await FeatureGateHost.Eventually(() => changes.Contains("Search"), "the new remote value raises Changed");
        host.Gate().GetSelector("Search").ShouldBe(3);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
