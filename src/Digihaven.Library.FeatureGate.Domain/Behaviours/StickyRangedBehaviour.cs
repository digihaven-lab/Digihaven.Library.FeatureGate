using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     Weighted buckets summing to 100, like Ranged, but the bucket depends on the key: the same key always gets the same
///     1-based bucket. Two instances with the same weights are equal.
/// </summary>
internal sealed record StickyRangedBehaviour : IIntegerBehaviour, IStickyBehaviour, IWeightedBehaviour
{
    private readonly decimal[] _weights;

    public StickyRangedBehaviour(IReadOnlyList<decimal> weights)
    {
        _weights = BehaviourRules.RequireWeights(weights);
    }

    public bool Equals(StickyRangedBehaviour? other)
    {
        return other is not null && BehaviourRules.SameWeights(_weights, other._weights);
    }

    public FeatureType Type => FeatureType.StickyRanged;

    public int Evaluate(IEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return BehaviourRules.PickBucket(_weights, context.KeyedRoll ?? throw StickyRead.KeyRequired(Type));
    }

    public IReadOnlyList<decimal> Weights => _weights;

    public override int GetHashCode()
    {
        return BehaviourRules.WeightsHashCode(_weights);
    }
}
