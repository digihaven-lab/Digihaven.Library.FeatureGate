using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

internal sealed record SelectorBehaviour : IIntegerBehaviour
{
    public SelectorBehaviour(int value)
    {
        Value = value;
    }

    public int Value { get; }

    public FeatureType Type => FeatureType.Selector;

    public int Evaluate(IEvaluationContext context)
    {
        return Value;
    }
}
