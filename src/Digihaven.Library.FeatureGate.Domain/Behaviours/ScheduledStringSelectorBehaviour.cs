using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

internal sealed record ScheduledStringSelectorBehaviour : IStringBehaviour
{
    public ScheduledStringSelectorBehaviour(Schedule<string> schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        Schedule = schedule;
    }

    public Schedule<string> Schedule { get; }

    public FeatureType Type => FeatureType.ScheduledStringSelector;

    public string Evaluate(IEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Schedule.Resolve(context.UtcNow);
    }
}
