using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class StickyPercentageBehaviourTests
{
    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    public void Constructor_OutOfRange_Throws(double percentage)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new StickyPercentageBehaviour((decimal)percentage))
            .Message.ShouldContain("between 0 and 100");
    }

    [Theory]
    [InlineData(25, 0.2499, true)]
    [InlineData(25, 0.25, false)]
    [InlineData(0, 0.0, false)]
    [InlineData(100, 0.9999, true)]
    public void Evaluate_UsesTheKeyedRoll(double percentage, double keyedRoll, bool expected)
    {
        var context = new FixedEvaluationContext(0.5, keyedRoll: keyedRoll);

        new StickyPercentageBehaviour((decimal)percentage).Evaluate(context).ShouldBe(expected);
        context.RollCount.ShouldBe(0); // never a random roll
    }

    [Fact]
    public void Evaluate_WithoutKey_Throws()
    {
        Should.Throw<FeatureGateException>(() =>
                new StickyPercentageBehaviour(25).Evaluate(new FixedEvaluationContext()))
            .Message.ShouldContain("overload that takes a key");
    }

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new StickyPercentageBehaviour(25).Evaluate(null!));
    }

    [Fact]
    public void Type_IsStickyPercentage()
    {
        var behaviour = new StickyPercentageBehaviour(12.5m);

        behaviour.Type.ShouldBe(FeatureType.StickyPercentage);
        behaviour.Percentage.ShouldBe(12.5m);
        behaviour.ShouldBe(new StickyPercentageBehaviour(12.5m));
    }
}
