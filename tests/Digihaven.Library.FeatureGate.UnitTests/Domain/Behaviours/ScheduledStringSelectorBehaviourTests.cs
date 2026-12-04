using System.Globalization;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class ScheduledStringSelectorBehaviourTests
{
    private static readonly Schedule<string> Schedule = new("none",
    [
        new ScheduleWindow<string>(UtcInstant.Parse("2026-12-01T00:00:00Z", "From"),
            UtcInstant.Parse("2026-12-26T00:00:00Z", "To"), "christmas")
    ]);

    [Theory]
    [InlineData("2026-12-10T12:00:00Z", "christmas")]
    [InlineData("2026-12-26T00:00:00Z", "none")]
    public void Evaluate_UsesContextUtcNow(string now, string expected)
    {
        var behaviour = new ScheduledStringSelectorBehaviour(Schedule);

        behaviour.Evaluate(new FixedEvaluationContext(utcNow: DateTimeOffset.Parse(now, CultureInfo.InvariantCulture)))
            .ShouldBe(expected);
        behaviour.Schedule.ShouldBeSameAs(Schedule);
        behaviour.Type.ShouldBe(FeatureType.ScheduledStringSelector);
    }

    [Fact]
    public void Constructor_OrEvaluate_WithNull_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new ScheduledStringSelectorBehaviour(null!));
        Should.Throw<ArgumentNullException>(() => new ScheduledStringSelectorBehaviour(Schedule).Evaluate(null!));
    }
}
