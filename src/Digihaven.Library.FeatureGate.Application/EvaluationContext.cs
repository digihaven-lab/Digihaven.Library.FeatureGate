using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Behaviours;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>Gives domain behaviours access to randomness and time through the driven ports.</summary>
internal sealed class EvaluationContext : IEvaluationContext
{
    private readonly IRandomSource _random;
    private readonly TimeProvider _time;

    public EvaluationContext(IRandomSource random, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(time);

        _random = random;
        _time = time;
    }

    public DateTimeOffset UtcNow => _time.GetUtcNow();

    /// <summary>Reads without a key have no keyed roll: see <see cref="KeyedEvaluationContext" />.</summary>
    public double? KeyedRoll => null;

    public double NextRoll()
    {
        return _random.NextDouble();
    }
}
