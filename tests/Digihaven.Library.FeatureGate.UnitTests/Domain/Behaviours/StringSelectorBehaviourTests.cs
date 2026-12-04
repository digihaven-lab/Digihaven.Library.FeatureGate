using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class StringSelectorBehaviourTests
{
    [Fact]
    public void Evaluate_ReturnsFixedValue()
    {
        var behaviour = new StringSelectorBehaviour("dark");

        behaviour.Evaluate(new FixedEvaluationContext()).ShouldBe("dark");
        behaviour.Value.ShouldBe("dark");
        behaviour.Type.ShouldBe(FeatureType.StringSelector);
    }

    [Fact]
    public void Constructor_Null_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new StringSelectorBehaviour(null!));
    }
}
