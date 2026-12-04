using Digihaven.Library.FeatureGate.Application.Ports.Driven;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Randomness;

/// <summary>Thread-safe randomness from <see cref="Random.Shared" />.</summary>
internal sealed class SystemRandomSource : IRandomSource
{
    public double NextDouble()
    {
        return Random.Shared.NextDouble();
    }
}
