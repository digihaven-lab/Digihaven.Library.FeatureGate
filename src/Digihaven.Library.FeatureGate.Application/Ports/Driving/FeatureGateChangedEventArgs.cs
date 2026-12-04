namespace Digihaven.Library.FeatureGate.Application.Ports.Driving;

/// <summary>The features whose definition or value changed (see <see cref="IFeatureGate.Changed" />).</summary>
public sealed class FeatureGateChangedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    public FeatureGateChangedEventArgs(IReadOnlyCollection<string> features)
    {
        ArgumentNullException.ThrowIfNull(features);
        Features = features;
    }

    /// <summary>
    ///     Names of the changed features. A name missing from the current <see cref="IFeatureGate.Features" /> was removed.
    /// </summary>
    public IReadOnlyCollection<string> Features { get; }
}
