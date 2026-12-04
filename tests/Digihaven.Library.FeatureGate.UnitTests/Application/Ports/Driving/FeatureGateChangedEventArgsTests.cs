using Digihaven.Library.FeatureGate.Application.Ports.Driving;

namespace Digihaven.Library.FeatureGate.UnitTests.Application.Ports.Driving;

public class FeatureGateChangedEventArgsTests
{
    [Fact]
    public void Constructor_ExposesTheFeatures()
    {
        new FeatureGateChangedEventArgs(["A", "B"]).Features.ShouldBe(["A", "B"]);
    }

    [Fact]
    public void Constructor_NullFeatures_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new FeatureGateChangedEventArgs(null!));
    }
}
