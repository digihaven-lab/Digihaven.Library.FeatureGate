using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class PercentageBehaviourTests
{
    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    public void Constructor_OutOfRange_Throws(double percentage)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new PercentageBehaviour((decimal)percentage))
            .Message.ShouldContain("between 0 and 100");
    }

    [Theory]
    [InlineData(25, 0.0, true)]
    [InlineData(25, 0.2499, true)]
    [InlineData(25, 0.25, false)]
    [InlineData(25, 0.99, false)]
    [InlineData(0, 0.0, false)]
    [InlineData(100, 0.999999, true)]
    [InlineData(12.5, 0.124, true)]
    [InlineData(12.5, 0.125, false)]
    public void Evaluate_ComparesRollWithPercentage(double percentage, double roll, bool expected)
    {
        var behaviour = new PercentageBehaviour((decimal)percentage);
        var context = new FixedEvaluationContext(roll);

        behaviour.Evaluate(context).ShouldBe(expected);
        context.RollCount.ShouldBe(1);
        behaviour.Percentage.ShouldBe((decimal)percentage);
        behaviour.Type.ShouldBe(FeatureType.Percentage);
    }

    [Fact]
    public void Evaluate_RollsOnEveryCall()
    {
        var behaviour = new PercentageBehaviour(50);
        var context = new FixedEvaluationContext(0.1);

        behaviour.Evaluate(context);
        behaviour.Evaluate(context);

        context.RollCount.ShouldBe(2);
    }

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new PercentageBehaviour(50).Evaluate(null!));
    }
}
