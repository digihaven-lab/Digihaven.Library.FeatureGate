using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.IntegrationTests.RemoteCustom;

/// <summary>A consumer-defined provider (e.g. a cache or a vendor SDK) plugged in with AddRemoteProvider.</summary>
public class CustomProviderTests
{
    private static readonly Dictionary<string, string?> Config = new()
    {
        ["FeatureGate:Settings:Polling:Enabled"] = "true",
        ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
        ["FeatureGate:Features:Theme:Type"] = "StringSelector",
        ["FeatureGate:Features:Theme:Value"] = "light",
        ["FeatureGate:Features:Theme:Remote:Source"] = "Custom",
        ["FeatureGate:Features:Theme:Remote:Key"] = "theme"
    };

    [Fact]
    public async Task CustomProvider_AppliesValue_FallsBackWhenBroken_RecoversWhenFixed()
    {
        var database = new FakeDatabase { Value = "\"dark\"" };
        using var host = await FeatureGateHost.StartAsync(
            Config,
            services: s => s.AddSingleton(database),
            featureGateBuilder: b => b.AddRemoteProvider<CustomFeatureProvider>());

        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "dark",
            "the database value is applied");

        database.Broken = true;
        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "light",
            "a failing database falls back to appsettings");

        database.Broken = false;
        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "dark",
            "the database value comes back");

        database.Requests.ShouldAllBe(r => r.Key == "theme" && r.Type == FeatureType.StringSelector);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AddFeatureGateTwice_AndSameProviderTwice_DoNotDuplicateRegistrations()
    {
        var database = new FakeDatabase { Value = "\"dark\"" };
        using var host = await FeatureGateHost.StartAsync(
            Config,
            services: s =>
            {
                s.AddSingleton(database);
                s.AddFeatureGate(new ConfigurationBuilder().Build());
            },
            featureGateBuilder: b =>
                b.AddRemoteProvider<CustomFeatureProvider>().AddRemoteProvider<CustomFeatureProvider>());

        host.Services.GetServices<IFeatureValueProvider>().Select(p => p.Name).ShouldBe(["Http", "Custom"]);
        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "dark",
            "the database value is applied");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    internal sealed class FakeDatabase
    {
        public volatile bool Broken;
        public string? Value { get; set; }

        public ConcurrentQueue<RemoteValueRequest> Requests { get; } = new();
    }

    internal sealed class CustomFeatureProvider(FakeDatabase database) : IFeatureValueProvider
    {
        public string Name => "Custom";

        public Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
        {
            database.Requests.Enqueue(request);
            return database.Broken
                ? throw new InvalidOperationException("database down")
                : Task.FromResult(database.Value);
        }
    }
}
