using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;

namespace Digihaven.Library.FeatureGate.IntegrationTests.HotReload;

/// <summary>Configuration changes reach IFeatureGate through IOptionsMonitor, without restart.</summary>
public sealed class HotReloadTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "featuregate-" + Guid.NewGuid().ToString("N"));

    public HotReloadTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    private static Dictionary<string, string?> Selector(string value)
    {
        return new Dictionary<string, string?>
        {
            ["FeatureGate:Features:ApiVersion:Type"] = "Selector",
            ["FeatureGate:Features:ApiVersion:Value"] = value
        };
    }

    [Fact]
    public async Task Reload_ValidChange_IsVisibleImmediately()
    {
        var source = new ReloadableConfigurationSource(Selector("1"));
        using var host = FeatureGateHost.Build(c => c.Add(source));
        await host.StartAsync(TestContext.Current.CancellationToken);

        host.Gate().GetSelector("ApiVersion").ShouldBe(1);

        source.Provider.Replace(new Dictionary<string, string?>(Selector("2"))
        {
            ["FeatureGate:Features:Theme:Type"] = "StringSelector", ["FeatureGate:Features:Theme:Value"] = "dark"
        });

        host.Gate().GetSelector("ApiVersion").ShouldBe(2);
        host.Gate().GetStringSelector("Theme").ShouldBe("dark");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Reload_InvalidChange_KeepsPreviousConfiguration()
    {
        var source = new ReloadableConfigurationSource(Selector("1"));
        using var host = FeatureGateHost.Build(c => c.Add(source));
        await host.StartAsync(TestContext.Current.CancellationToken);

        source.Provider.Replace(Selector("not-a-number"));

        host.Gate().GetSelector("ApiVersion").ShouldBe(1);

        source.Provider.Replace(Selector("3"));

        host.Gate().GetSelector("ApiVersion").ShouldBe(3);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Reload_AppSettingsFileSaved_IsPickedUp()
    {
        var path = Path.Combine(_directory, "appsettings.json");
        await File.WriteAllTextAsync(path,
            """{ "FeatureGate": { "Features": { "NewCheckout": { "Type": "Boolean", "Value": false } } } }""",
            TestContext.Current.CancellationToken);

        using var host = FeatureGateHost.Build(c => c.AddJsonFile(path, false, true));
        await host.StartAsync(TestContext.Current.CancellationToken);
        host.Gate().IsEnabled("NewCheckout").ShouldBeFalse();

        await File.WriteAllTextAsync(path,
            """{ "FeatureGate": { "Features": { "NewCheckout": { "Type": "Boolean", "Value": true } } } }""",
            TestContext.Current.CancellationToken);

        await FeatureGateHost.Eventually(() => host.Gate().IsEnabled("NewCheckout"),
            "the saved appsettings.json is reloaded");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Reload_Changed_IsRaisedForChangedFeaturesOnly()
    {
        var source = new ReloadableConfigurationSource(new Dictionary<string, string?>(Selector("1"))
        {
            ["FeatureGate:Features:Theme:Type"] = "StringSelector", ["FeatureGate:Features:Theme:Value"] = "dark"
        });
        using var host = FeatureGateHost.Build(c => c.Add(source));
        await host.StartAsync(TestContext.Current.CancellationToken);
        var changes = new ConcurrentQueue<string[]>();
        host.Gate().Changed += (_, args) => changes.Enqueue([.. args.Features]);

        source.Provider.Replace(new Dictionary<string, string?>(Selector("2"))
        {
            ["FeatureGate:Features:Theme:Type"] = "StringSelector", ["FeatureGate:Features:Theme:Value"] = "dark"
        });

        changes.ShouldHaveSingleItem().ShouldBe(["ApiVersion"]);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
