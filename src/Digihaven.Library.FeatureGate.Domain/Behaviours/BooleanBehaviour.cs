using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

internal sealed record BooleanBehaviour : IBooleanBehaviour
{
    public BooleanBehaviour(bool value)
    {
        Value = value;
    }

    public bool Value { get; }

    public FeatureType Type => FeatureType.Boolean;

    public bool Evaluate(IEvaluationContext context)
    {
        return Value;
    }
}
