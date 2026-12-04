using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>Turns a raw remote payload into a validated behaviour of the feature's declared type.</summary>
internal interface IRemoteValueParser
{
    /// <exception cref="Domain.Exceptions.InvalidFeatureDefinitionException">The payload is invalid.</exception>
    IFeatureBehaviour Parse(Feature feature, string payload);
}
