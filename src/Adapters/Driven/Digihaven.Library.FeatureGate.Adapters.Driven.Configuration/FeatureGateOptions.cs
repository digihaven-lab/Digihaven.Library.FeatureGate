using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;

/// <summary>
///     Options carried by <c>IOptionsMonitor</c>: either the parsed catalog or the error that prevented it.
///     The error is kept instead of thrown so that an invalid hot reload never breaks the reload thread.
/// </summary>
internal sealed class FeatureGateOptions
{
    public FeatureCatalog? Catalog { get; set; }

    public InvalidFeatureDefinitionException? Error { get; set; }
}
