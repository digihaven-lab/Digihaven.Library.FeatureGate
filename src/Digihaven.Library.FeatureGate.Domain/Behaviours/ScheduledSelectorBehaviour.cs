using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

internal sealed record ScheduledSelectorBehaviour : IIntegerBehaviour
{
    public ScheduledSelectorBehaviour(Schedule<int> schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        Schedule = schedule;
    }

    public Schedule<int> Schedule { get; }

    public FeatureType Type => FeatureType.ScheduledSelector;

    public int Evaluate(IEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Schedule.Resolve(context.UtcNow);
    }
}
