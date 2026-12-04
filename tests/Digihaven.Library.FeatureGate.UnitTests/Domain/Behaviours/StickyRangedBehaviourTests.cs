using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class StickyRangedBehaviourTests
{
    [Fact]
    public void Constructor_WeightsNotSummingTo100_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new StickyRangedBehaviour([10, 60]))
            .Message.ShouldContain("must sum to 100");
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.0999, 1)]
    [InlineData(0.10, 2)]
    [InlineData(0.6999, 2)]
    [InlineData(0.70, 3)]
    [InlineData(0.9999, 3)]
    public void Evaluate_PicksTheBucketOfTheKeyedRoll(double keyedRoll, int expected)
    {
        var context = new FixedEvaluationContext(0.5, keyedRoll: keyedRoll);

        new StickyRangedBehaviour([10, 60, 30]).Evaluate(context).ShouldBe(expected);
        context.RollCount.ShouldBe(0);
    }

    [Fact]
    public void Evaluate_WithoutKey_Throws()
    {
        Should
            .Throw<FeatureGateException>(() => new StickyRangedBehaviour([100]).Evaluate(new FixedEvaluationContext()))
            .Message.ShouldContain("StickyRanged feature answers per key");
    }

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new StickyRangedBehaviour([100]).Evaluate(null!));
    }

    [Fact]
    public void Equals_ComparesWeights()
    {
        var behaviour = new StickyRangedBehaviour([50, 50]);

        behaviour.Type.ShouldBe(FeatureType.StickyRanged);
        behaviour.Weights.ShouldBe([50m, 50m]);
        behaviour.ShouldBe(new StickyRangedBehaviour([50.0m, 50]));
        behaviour.GetHashCode().ShouldBe(new StickyRangedBehaviour([50, 50]).GetHashCode());
        behaviour.ShouldNotBe(new StickyRangedBehaviour([40, 60]));
        behaviour.Equals(null).ShouldBeFalse();
    }
}
