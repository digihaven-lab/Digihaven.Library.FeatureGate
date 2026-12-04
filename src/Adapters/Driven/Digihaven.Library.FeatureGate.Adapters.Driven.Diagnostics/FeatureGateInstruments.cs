using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;

/// <summary>
///     The library's metrics (<see cref="Meter" /> named <see cref="Name" />) and traces (<see cref="ActivitySource" />,
///     same name).
///     The meter comes from <see cref="IMeterFactory" /> when the application registered metrics (every host does), so
///     that
///     it is scoped to the service provider; otherwise the instance creates and owns it.
/// </summary>
internal sealed class FeatureGateInstruments : IDisposable
{
    /// <summary>Name of the meter and of the activity source: listen to it to collect the library's metrics and traces.</summary>
    public const string Name = "Digihaven.Library.FeatureGate";

    private static readonly string? Version = typeof(FeatureGateInstruments).Assembly.GetName().Version?.ToString();
    private static readonly Lazy<FeatureGateInstruments> SharedInstance = new(() => new FeatureGateInstruments());

    private readonly bool _ownsMeter;

    public FeatureGateInstruments(IMeterFactory? meterFactory = null)
    {
        _ownsMeter = meterFactory is null;
        Meter = meterFactory?.Create(new MeterOptions(Name) { Version = Version }) ?? new Meter(Name, Version);

        Refreshes = Meter.CreateCounter<long>(
            "featuregate.remote.refreshes",
            "{refresh}",
            "Remote refreshes, by feature, source and outcome (success, no_value, failure, last_known_good).");
        FetchDuration = Meter.CreateHistogram<double>(
            "featuregate.remote.fetch.duration",
            "s",
            "Duration of remote fetches, by feature, source and outcome.");
        Evaluations = Meter.CreateCounter<long>(
            "featuregate.evaluations",
            "{evaluation}",
            "Feature reads, by feature, type and variant (the returned value, for boolean and integer results).");
    }

    /// <summary>Instruments with a meter of their own, for diagnostics created without dependency injection.</summary>
    public static FeatureGateInstruments Shared => SharedInstance.Value;

    /// <summary>One activity per remote fetch: <c>FeatureGate remote fetch</c>.</summary>
    public static ActivitySource ActivitySource { get; } = new(Name, Version);

    public Meter Meter { get; }

    public Counter<long> Refreshes { get; }

    public Histogram<double> FetchDuration { get; }

    public Counter<long> Evaluations { get; }

    public void Dispose()
    {
        if (_ownsMeter)
        {
            Meter.Dispose();
        }
    }
}
