using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class BehaviourRulesTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(12.5)]
    [InlineData(100)]
    public void RequirePercentage_InRange_ReturnsIt(double percentage)
    {
        BehaviourRules.RequirePercentage((decimal)percentage).ShouldBe((decimal)percentage);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void RequirePercentage_OutOfRange_Throws(double percentage)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => BehaviourRules.RequirePercentage((decimal)percentage));
    }

    [Fact]
    public void RequireWeights_Valid_ReturnsACopy()
    {
        decimal[] weights = [10, 60, 30];

        var copy = BehaviourRules.RequireWeights(weights);

        copy.ShouldBe(weights);
        copy.ShouldNotBeSameAs(weights);
    }

    [Fact]
    public void RequireWeights_Invalid_Throws()
    {
        Should.Throw<ArgumentNullException>(() => BehaviourRules.RequireWeights(null!));
        Should.Throw<InvalidFeatureDefinitionException>(() => BehaviourRules.RequireWeights([])).Message
            .ShouldContain("at least one weight");
        Should.Throw<InvalidFeatureDefinitionException>(() => BehaviourRules.RequireWeights([-10, 110])).Message
            .ShouldContain("must not be negative");
        Should.Throw<InvalidFeatureDefinitionException>(() => BehaviourRules.RequireWeights([10, 10])).Message
            .ShouldContain("must sum to 100");
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.0999, 1)]
    [InlineData(0.10, 2)]
    [InlineData(0.70, 3)]
    [InlineData(0.9999, 3)]
    public void PickBucket_ReturnsTheOneBasedBucket(double roll, int expected)
    {
        BehaviourRules.PickBucket([10, 60, 30], roll).ShouldBe(expected);
    }

    [Fact]
    public void PickBucket_ZeroWeight_IsNeverPicked()
    {
        BehaviourRules.PickBucket([0, 100], 0.0).ShouldBe(2);
    }

    [Theory]
    [InlineData(25, 0.2499, true)]
    [InlineData(25, 0.25, false)]
    public void IsWithin_ComparesTheRollWithThePercentage(double percentage, double roll, bool expected)
    {
        BehaviourRules.IsWithin((decimal)percentage, roll).ShouldBe(expected);
    }

    [Fact]
    public void SameWeightsAndHashCode_CompareByContent()
    {
        BehaviourRules.SameWeights([10, 90], [10.0m, 90]).ShouldBeTrue();
        BehaviourRules.SameWeights([10, 90], [90, 10]).ShouldBeFalse();
        BehaviourRules.WeightsHashCode([10, 90]).ShouldBe(BehaviourRules.WeightsHashCode([10.0m, 90]));
    }
}
