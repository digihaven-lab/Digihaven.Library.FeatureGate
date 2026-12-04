using System.Diagnostics.Metrics;
using BenchmarkDotNet.Attributes;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.Benchmarks;

/// <summary>
///     The read path of <see cref="IFeatureGate" />, for every feature type, with and without a metrics listener on
///     <c>featuregate.evaluations</c>. Without a listener, reads allocate nothing, except the evaluation context of a
///     sticky read.
/// </summary>
[MemoryDiagnoser]
public class ReadBenchmarks : IDisposable
{
    private IFeatureGate _gate = null!;
    private MeterListener? _listener;
    private ServiceProvider _provider = null!;

    /// <summary>Whether a listener collects <c>featuregate.evaluations</c> (the cost of metrics on every read).</summary>
    [Params(false, true)]
    public bool MetricsListener { get; set; }

    [GlobalCleanup]
    public void Dispose()
    {
        _listener?.Dispose();
        _provider.Dispose();
        GC.SuppressFinalize(this);
    }

    [GlobalSetup]
    public void Setup()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FeatureGate:Features:NewCheckout:Type"] = "Boolean",
            ["FeatureGate:Features:NewCheckout:Value"] = "true",
            ["FeatureGate:Features:BetaUi:Type"] = "Percentage",
            ["FeatureGate:Features:BetaUi:Value"] = "25",
            ["FeatureGate:Features:NewSearch:Type"] = "StickyPercentage",
            ["FeatureGate:Features:NewSearch:Value"] = "25",
            ["FeatureGate:Features:Pricing:Type"] = "Ranged",
            ["FeatureGate:Features:Pricing:Value:0"] = "10",
            ["FeatureGate:Features:Pricing:Value:1"] = "60",
            ["FeatureGate:Features:Pricing:Value:2"] = "30",
            ["FeatureGate:Features:Layout:Type"] = "StickyRanged",
            ["FeatureGate:Features:Layout:Value:0"] = "50",
            ["FeatureGate:Features:Layout:Value:1"] = "50",
            ["FeatureGate:Features:ApiVersion:Type"] = "Selector",
            ["FeatureGate:Features:ApiVersion:Value"] = "2",
            ["FeatureGate:Features:Theme:Type"] = "StringSelector",
            ["FeatureGate:Features:Theme:Value"] = "dark",
            ["FeatureGate:Features:Campaign:Type"] = "ScheduledSelector",
            ["FeatureGate:Features:Campaign:Default"] = "0",
            ["FeatureGate:Features:Campaign:Schedule:0:From"] = "2026-12-01T00:00:00Z",
            ["FeatureGate:Features:Campaign:Schedule:0:To"] = "2026-12-24T00:00:00Z",
            ["FeatureGate:Features:Campaign:Schedule:0:Value"] = "1",
            ["FeatureGate:Features:Campaign:Schedule:1:From"] = "2026-12-24T00:00:00Z",
            ["FeatureGate:Features:Campaign:Schedule:1:Value"] = "2"
        }).Build();

        var services = new ServiceCollection();
        services.AddFeatureGate(configuration);
        _provider = services.BuildServiceProvider();
        _gate = _provider.GetRequiredService<IFeatureGate>();

        if (MetricsListener)
        {
            _listener = new MeterListener
            {
                InstrumentPublished = (instrument, listener) =>
                {
                    if (instrument.Meter.Name == "Digihaven.Library.FeatureGate")
                    {
                        listener.EnableMeasurementEvents(instrument);
                    }
                }
            };
            _listener.SetMeasurementEventCallback<long>(static (_, _, _, _) => { });
            _listener.Start();
        }
    }

    [Benchmark(Baseline = true)]
    public bool Boolean()
    {
        return _gate.IsEnabled("NewCheckout");
    }

    [Benchmark]
    public bool Percentage()
    {
        return _gate.IsEnabled("BetaUi");
    }

    [Benchmark]
    public bool StickyPercentage()
    {
        return _gate.IsEnabled("NewSearch", "user-42");
    }

    [Benchmark]
    public int Ranged()
    {
        return _gate.GetSelector("Pricing");
    }

    [Benchmark]
    public int StickyRanged()
    {
        return _gate.GetSelector("Layout", "tenant-7");
    }

    [Benchmark]
    public int Selector()
    {
        return _gate.GetSelector("ApiVersion");
    }

    [Benchmark]
    public int ScheduledSelector()
    {
        return _gate.GetSelector("Campaign");
    }

    [Benchmark]
    public string StringSelector()
    {
        return _gate.GetStringSelector("Theme");
    }

    [Benchmark]
    public int Features()
    {
        return _gate.Features.Count;
    }

    [Benchmark]
    public FeatureDetails Details()
    {
        return _gate.GetDetails("NewCheckout");
    }
}
