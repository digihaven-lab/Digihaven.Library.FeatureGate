using System.Diagnostics.Metrics;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Observability;

/// <summary>Metrics and logs of a real host: the meter comes from the host's IMeterFactory, logs from its ILoggerFactory.</summary>
public sealed class MetricsAndLogsTests : IAsyncLifetime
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

    [Fact]
    public async Task Host_RemoteRefreshesAndReads_AreMeasuredAndLogged()
    {
        _server.Respond("search-version", "2");
        _server.Fail("pricing", 500);
        var logs = new FakeLogCollector();
        using var host = FeatureGateHost.Build(
            c => c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FeatureGate:Settings:Http:BaseUrl"] = FakeRemoteServer.BaseUrl,
                ["FeatureGate:Features:Search:Type"] = "Selector",
                ["FeatureGate:Features:Search:Value"] = "1",
                ["FeatureGate:Features:Search:Remote:Source"] = "Http",
                ["FeatureGate:Features:Search:Remote:Key"] = "search-version",
                ["FeatureGate:Features:Pricing:Type"] = "Ranged",
                ["FeatureGate:Features:Pricing:Value:0"] = "100",
                ["FeatureGate:Features:Pricing:Remote:Source"] = "Http",
                ["FeatureGate:Features:Pricing:Remote:Key"] = "pricing"
            }),
            _server,
            services => services.AddLogging(b =>
                b.SetMinimumLevel(LogLevel.Debug).AddProvider(new FakeLoggerProvider(logs))));
        var meters = host.Services.GetRequiredService<IMeterFactory>();
        using var refreshes =
            new MetricCollector<long>(meters, "Digihaven.Library.FeatureGate", "featuregate.remote.refreshes");
        using var evaluations =
            new MetricCollector<long>(meters, "Digihaven.Library.FeatureGate", "featuregate.evaluations");

        await host.StartAsync(TestContext.Current.CancellationToken);
        await FeatureGateHost.Eventually(() => refreshes.GetMeasurementSnapshot().Count == 2,
            "both features are fetched once");
        host.Gate().GetSelector("Search").ShouldBe(2);

        var outcomes = refreshes.GetMeasurementSnapshot()
            .ToDictionary(m => (string)m.Tags["feature"]!, m => (string)m.Tags["outcome"]!);
        outcomes.ShouldBe(new Dictionary<string, string> { ["Search"] = "success", ["Pricing"] = "failure" }, true);
        var evaluation = evaluations.GetMeasurementSnapshot().ShouldHaveSingleItem();
        evaluation.Tags["feature"].ShouldBe("Search");
        evaluation.Tags["variant"].ShouldBe("2");

        var records = logs.GetSnapshot();
        records.ShouldContain(r => r.Id.Id == 1001 && r.Message.Contains("'Search'", StringComparison.Ordinal));
        records.ShouldContain(r =>
            r.Id.Id == 1002 && r.Level == LogLevel.Warning &&
            r.Message.Contains("'Pricing'", StringComparison.Ordinal));
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
