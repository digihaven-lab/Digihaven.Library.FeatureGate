using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     Weighted buckets summing to 100. Returns the 1-based bucket picked at random on every call:
///     [10, 60, 30] gives 1 for 10% of calls, 2 for 60% and 3 for 30%. Two instances with the same weights are equal.
/// </summary>
internal sealed record RangedBehaviour : IIntegerBehaviour, IWeightedBehaviour
{
    private readonly decimal[] _weights;

    public RangedBehaviour(IReadOnlyList<decimal> weights)
    {
        _weights = BehaviourRules.RequireWeights(weights);
    }

    public bool Equals(RangedBehaviour? other)
    {
        return other is not null && BehaviourRules.SameWeights(_weights, other._weights);
    }

    public FeatureType Type => FeatureType.Ranged;

    public int Evaluate(IEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return BehaviourRules.PickBucket(_weights, context.NextRoll());
    }

    public IReadOnlyList<decimal> Weights => _weights;

    public override int GetHashCode()
    {
        return BehaviourRules.WeightsHashCode(_weights);
    }
}
