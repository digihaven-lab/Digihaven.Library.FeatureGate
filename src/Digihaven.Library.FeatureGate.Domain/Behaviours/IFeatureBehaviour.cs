using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>How a feature computes its value.</summary>
internal interface IFeatureBehaviour
{
    FeatureType Type { get; }
}

/// <summary>Behaviour returning a boolean (Boolean, Percentage).</summary>
internal interface IBooleanBehaviour : IFeatureBehaviour
{
    bool Evaluate(IEvaluationContext context);
}

/// <summary>Behaviour returning an integer (Selector, Ranged, ScheduledSelector).</summary>
internal interface IIntegerBehaviour : IFeatureBehaviour
{
    int Evaluate(IEvaluationContext context);
}

/// <summary>Behaviour returning a string (StringSelector, ScheduledStringSelector).</summary>
internal interface IStringBehaviour : IFeatureBehaviour
{
    string Evaluate(IEvaluationContext context);
}
