using System.Diagnostics.Metrics;
using Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Diagnostics;

public class FeatureGateInstrumentsTests
{
    [Fact]
    public void Constructor_WithoutFactory_OwnsANamedMeter()
    {
        var instruments = new FeatureGateInstruments();

        instruments.Meter.Name.ShouldBe("Digihaven.Library.FeatureGate");
        instruments.Refreshes.Name.ShouldBe("featuregate.remote.refreshes");
        instruments.FetchDuration.Name.ShouldBe("featuregate.remote.fetch.duration");
        instruments.FetchDuration.Unit.ShouldBe("s");
        instruments.Evaluations.Name.ShouldBe("featuregate.evaluations");
        FeatureGateInstruments.ActivitySource.Name.ShouldBe("Digihaven.Library.FeatureGate");

        instruments.Dispose();
        instruments.Dispose(); // idempotent
    }

    [Fact]
    public void Constructor_WithFactory_UsesTheFactoryMeter()
    {
        using var provider = new ServiceCollection().AddMetrics().BuildServiceProvider();
        var factory = provider.GetRequiredService<IMeterFactory>();

        var instruments = new FeatureGateInstruments(factory);
        instruments.Dispose(); // the factory owns its meter: still usable

        instruments.Meter.Name.ShouldBe("Digihaven.Library.FeatureGate");
        Should.NotThrow(() => instruments.Refreshes.Add(1));
    }

    [Fact]
    public void Shared_IsOneInstance()
    {
        FeatureGateInstruments.Shared.ShouldBeSameAs(FeatureGateInstruments.Shared);
    }
}
