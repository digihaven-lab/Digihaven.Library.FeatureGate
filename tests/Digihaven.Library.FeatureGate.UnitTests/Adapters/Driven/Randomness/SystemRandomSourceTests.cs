using Digihaven.Library.FeatureGate.Adapters.Driven.Randomness;
using Digihaven.Library.FeatureGate.Domain.Behaviours;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Randomness;

public class SystemRandomSourceTests
{
    [Fact]
    public void NextDouble_IsBetweenZeroInclusiveAndOneExclusive()
    {
        var random = new SystemRandomSource();

        for (var i = 0; i < 10_000; i++)
        {
            random.NextDouble().ShouldBeInRange(0, 0.9999999999);
        }
    }

    [Fact]
    public void NextDouble_DrivesRangedDistributionCloseToWeights()
    {
        var random = new SystemRandomSource();
        var behaviour = new RangedBehaviour([10, 60, 30]);
        var context = new RandomContext(random);
        var counts = new int[4];
        const int Draws = 100_000;

        for (var i = 0; i < Draws; i++)
        {
            counts[behaviour.Evaluate(context)]++;
        }

        ((double)counts[1] / Draws).ShouldBe(0.10, 0.01);
        ((double)counts[2] / Draws).ShouldBe(0.60, 0.01);
        ((double)counts[3] / Draws).ShouldBe(0.30, 0.01);
    }

    private sealed class RandomContext(SystemRandomSource random) : IEvaluationContext
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

        public double? KeyedRoll => null;

        public double NextRoll()
        {
            return random.NextDouble();
        }
    }
}
