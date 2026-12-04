using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

internal sealed record StringSelectorBehaviour : IStringBehaviour
{
    public StringSelectorBehaviour(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    public string Value { get; }

    public FeatureType Type => FeatureType.StringSelector;

    public string Evaluate(IEvaluationContext context)
    {
        return Value;
    }
}
