using Digihaven.Library.FeatureGate.Domain.Behaviours;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>The context of one read with a key: the shared context plus the stable roll of that feature and key.</summary>
internal sealed class KeyedEvaluationContext : IEvaluationContext
{
    private readonly IEvaluationContext _inner;

    public KeyedEvaluationContext(IEvaluationContext inner, double keyedRoll)
    {
        ArgumentNullException.ThrowIfNull(inner);

        _inner = inner;
        KeyedRoll = keyedRoll;
    }

    public DateTimeOffset UtcNow => _inner.UtcNow;

    public double? KeyedRoll { get; }

    public double NextRoll()
    {
        return _inner.NextRoll();
    }
}
