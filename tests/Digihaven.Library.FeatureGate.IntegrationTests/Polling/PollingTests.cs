using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Polling;

/// <summary>The polling BackgroundService inside a real IHost, enabled or disabled through appsettings.</summary>
public sealed class PollingTests : IAsyncLifetime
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

    private static Dictionary<string, string?> Config(string globalPollingEnabled, string? featurePollingEnabled = null)
    {
        var config = new Dictionary<string, string?>
        {
            ["FeatureGate:Settings:Http:BaseUrl"] = FakeRemoteServer.BaseUrl,
            ["FeatureGate:Settings:Polling:Enabled"] = globalPollingEnabled,
            ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
            ["FeatureGate:Features:Search:Type"] = "Selector",
            ["FeatureGate:Features:Search:Value"] = "1",
            ["FeatureGate:Features:Search:Remote:Source"] = "Http",
            ["FeatureGate:Features:Search:Remote:Key"] = "search"
        };

        if (featurePollingEnabled is not null)
        {
            config["FeatureGate:Features:Search:Settings:Polling:Enabled"] = featurePollingEnabled;
        }

        return config;
    }

    [Fact]
    public async Task PollingEnabled_PicksUpEveryRemoteChange()
    {
        _server.Respond("search", "2");
        using var host = await FeatureGateHost.StartAsync(Config("true"), _server);
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "first fetch");

        _server.Respond("search", "3");

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 3, "the next poll sees the change");
        _server.Hits("search").ShouldBeGreaterThan(1);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task PollingDisabled_FetchesOnceAtStartOnly()
    {
        _server.Respond("search", "2");
        using var host = await FeatureGateHost.StartAsync(Config("false"), _server);
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "the one-time fetch at start");

        _server.Respond("search", "3");
        await Task.Delay(TimeSpan.FromMilliseconds(600), TestContext.Current.CancellationToken);

        host.Gate().GetSelector("Search").ShouldBe(2);
        _server.Hits("search").ShouldBe(1);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FeatureSetting_DisablesGloballyEnabledPolling()
    {
        _server.Respond("search", "2");
        using var host = await FeatureGateHost.StartAsync(Config("true", "false"), _server);
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "the one-time fetch at start");

        await Task.Delay(TimeSpan.FromMilliseconds(600), TestContext.Current.CancellationToken);

        _server.Hits("search").ShouldBe(1);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task StoppingHost_StopsPolling()
    {
        _server.Respond("search", "2");
        using var host = await FeatureGateHost.StartAsync(Config("true"), _server);
        await FeatureGateHost.Eventually(() => _server.Hits("search") >= 2, "polling runs");

        await host.StopAsync(TestContext.Current.CancellationToken);
        var hitsAfterStop = _server.Hits("search");
        await Task.Delay(TimeSpan.FromMilliseconds(400), TestContext.Current.CancellationToken);

        _server.Hits("search").ShouldBe(hitsAfterStop);
    }
}
