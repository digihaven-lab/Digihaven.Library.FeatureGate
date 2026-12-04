using Digihaven.Library.FeatureGate.Domain.Behaviours;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

internal sealed class FixedEvaluationContext(double roll = 0, DateTimeOffset? utcNow = null, double? keyedRoll = null)
    : IEvaluationContext
{
    public int RollCount { get; private set; }

    public DateTimeOffset UtcNow { get; } = utcNow ?? new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);

    public double? KeyedRoll { get; } = keyedRoll;

    public double NextRoll()
    {
        RollCount++;
        return roll;
    }
}
