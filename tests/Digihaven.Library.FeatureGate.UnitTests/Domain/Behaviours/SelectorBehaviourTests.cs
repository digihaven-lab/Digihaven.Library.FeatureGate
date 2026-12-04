using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class SelectorBehaviourTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public void Evaluate_ReturnsFixedValue(int value)
    {
        var behaviour = new SelectorBehaviour(value);

        behaviour.Evaluate(new FixedEvaluationContext()).ShouldBe(value);
        behaviour.Value.ShouldBe(value);
        behaviour.Type.ShouldBe(FeatureType.Selector);
    }
}
