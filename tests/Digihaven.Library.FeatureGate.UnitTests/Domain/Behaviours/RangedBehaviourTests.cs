using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class RangedBehaviourTests
{
    [Fact]
    public void Constructor_NoWeight_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new RangedBehaviour([]))
            .Message.ShouldContain("at least one weight");
    }

    [Fact]
    public void Constructor_NegativeWeight_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new RangedBehaviour([110, -10]))
            .Message.ShouldContain("must not be negative");
    }

    [Theory]
    [InlineData(10, 60, 20)]
    [InlineData(50, 60, 0)]
    public void Constructor_SumIsNot100_Throws(int a, int b, int c)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new RangedBehaviour([a, b, c]))
            .Message.ShouldContain("must sum to 100");
    }

    [Fact]
    public void Constructor_Null_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new RangedBehaviour(null!));
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.0999, 1)]
    [InlineData(0.1, 2)]
    [InlineData(0.6999, 2)]
    [InlineData(0.7, 3)]
    [InlineData(0.999999, 3)]
    public void Evaluate_ReturnsOneBasedBucketOfRoll(double roll, int expected)
    {
        var behaviour = new RangedBehaviour([10, 60, 30]);

        behaviour.Evaluate(new FixedEvaluationContext(roll)).ShouldBe(expected);
        behaviour.Weights.ShouldBe([10m, 60m, 30m]);
        behaviour.Type.ShouldBe(FeatureType.Ranged);
    }

    [Theory]
    [InlineData(0.0, 2)]
    [InlineData(0.49, 2)]
    [InlineData(0.5, 4)]
    public void Evaluate_ZeroWeightBucket_IsNeverSelected(double roll, int expected)
    {
        new RangedBehaviour([0, 50, 0, 50]).Evaluate(new FixedEvaluationContext(roll)).ShouldBe(expected);
    }

    [Fact]
    public void Evaluate_SingleBucket_AlwaysOne()
    {
        new RangedBehaviour([100]).Evaluate(new FixedEvaluationContext(0.999)).ShouldBe(1);
    }

    [Fact]
    public void Evaluate_NullContext_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new RangedBehaviour([100]).Evaluate(null!));
    }

    [Fact]
    public void Equals_SameWeights_AreEqual()
    {
        var first = new RangedBehaviour([10, 60, 30]);
        var second = new RangedBehaviour([10.0m, 60, 30]);

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentWeights_AreNotEqual()
    {
        var first = new RangedBehaviour([10, 60, 30]);

        first.ShouldNotBe(new RangedBehaviour([30, 60, 10]));
        first.ShouldNotBe(new RangedBehaviour([50, 50]));
        first.Equals(null).ShouldBeFalse();
    }
}
