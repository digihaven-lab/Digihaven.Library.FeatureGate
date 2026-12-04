using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     Enabled for <see cref="Percentage" />% of keys: the same key always gets the same answer. Raising the percentage
///     keeps
///     every key that was already enabled; lowering it keeps every key that was already disabled.
/// </summary>
internal sealed record StickyPercentageBehaviour : IBooleanBehaviour, IStickyBehaviour
{
    public StickyPercentageBehaviour(decimal percentage)
    {
        Percentage = BehaviourRules.RequirePercentage(percentage);
    }

    public decimal Percentage { get; }

    public FeatureType Type => FeatureType.StickyPercentage;

    public bool Evaluate(IEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return BehaviourRules.IsWithin(Percentage, context.KeyedRoll ?? throw StickyRead.KeyRequired(Type));
    }
}
