namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>A behaviour that picks a 1-based bucket among weights summing to 100 (Ranged, StickyRanged).</summary>
internal interface IWeightedBehaviour : IFeatureBehaviour
{
    IReadOnlyList<decimal> Weights { get; }
}
