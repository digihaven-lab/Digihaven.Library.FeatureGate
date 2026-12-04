namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>Source of randomness for Percentage and Ranged features.</summary>
internal interface IRandomSource
{
    /// <summary>A uniformly distributed number in [0, 1).</summary>
    double NextDouble();
}
