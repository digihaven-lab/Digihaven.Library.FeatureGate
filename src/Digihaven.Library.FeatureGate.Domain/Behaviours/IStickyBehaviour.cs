namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     A behaviour that answers the same for the same key (a user id, a tenant...): it rolls with
///     <see cref="IEvaluationContext.KeyedRoll" /> instead of a new random number, so it can only be read with a key.
/// </summary>
internal interface IStickyBehaviour : IFeatureBehaviour;
