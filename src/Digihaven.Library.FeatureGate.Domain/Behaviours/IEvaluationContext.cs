namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>What a behaviour may need at evaluation time. Supplied by the application layer.</summary>
internal interface IEvaluationContext
{
    /// <summary>The current UTC instant.</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>
    ///     The stable roll of the current read, in [0, 1), computed from the feature name and the caller's key
    ///     (<see cref="StickyHash" />); null when the read has no key. Only sticky behaviours use it.
    /// </summary>
    double? KeyedRoll { get; }

    /// <summary>A uniformly distributed number in [0, 1).</summary>
    double NextRoll();
}
