using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>Enabled for <see cref="Percentage" />% of calls. Pure random: every call rolls again.</summary>
internal sealed record PercentageBehaviour : IBooleanBehaviour
{
    public PercentageBehaviour(decimal percentage)
    {
        Percentage = BehaviourRules.RequirePercentage(percentage);
    }

    public decimal Percentage { get; }

    public FeatureType Type => FeatureType.Percentage;

    public bool Evaluate(IEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return BehaviourRules.IsWithin(Percentage, context.NextRoll());
    }
}
