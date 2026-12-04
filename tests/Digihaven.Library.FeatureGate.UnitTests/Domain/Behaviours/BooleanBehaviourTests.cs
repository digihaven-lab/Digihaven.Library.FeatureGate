using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class BooleanBehaviourTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Evaluate_ReturnsFixedValueWithoutRolling(bool value)
    {
        var context = new FixedEvaluationContext();
        var behaviour = new BooleanBehaviour(value);

        behaviour.Evaluate(context).ShouldBe(value);
        behaviour.Value.ShouldBe(value);
        behaviour.Type.ShouldBe(FeatureType.Boolean);
        context.RollCount.ShouldBe(0);
    }
}
