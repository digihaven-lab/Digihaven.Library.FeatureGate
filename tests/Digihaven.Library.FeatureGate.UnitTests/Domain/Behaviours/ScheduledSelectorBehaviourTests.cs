using System.Globalization;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class ScheduledSelectorBehaviourTests
{
    private static readonly Schedule<int> Schedule = new(0,
    [
        new ScheduleWindow<int>(UtcInstant.Parse("2026-12-01T00:00:00Z", "From"),
            UtcInstant.Parse("2026-12-24T00:00:00Z", "To"), 1),
        new ScheduleWindow<int>(UtcInstant.Parse("2026-12-24T00:00:00Z", "From"), null, 2)
    ]);

    [Theory]
    [InlineData("2026-11-30T23:59:59Z", 0)]
    [InlineData("2026-12-01T00:00:00Z", 1)]
    [InlineData("2026-12-24T00:00:00Z", 2)]
    [InlineData("2030-01-01T00:00:00Z", 2)]
    public void Evaluate_UsesContextUtcNow(string now, int expected)
    {
        var behaviour = new ScheduledSelectorBehaviour(Schedule);

        behaviour.Evaluate(new FixedEvaluationContext(utcNow: DateTimeOffset.Parse(now, CultureInfo.InvariantCulture)))
            .ShouldBe(expected);
        behaviour.Schedule.ShouldBeSameAs(Schedule);
        behaviour.Type.ShouldBe(FeatureType.ScheduledSelector);
    }

    [Fact]
    public void Constructor_OrEvaluate_WithNull_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new ScheduledSelectorBehaviour(null!));
        Should.Throw<ArgumentNullException>(() => new ScheduledSelectorBehaviour(Schedule).Evaluate(null!));
    }
}
