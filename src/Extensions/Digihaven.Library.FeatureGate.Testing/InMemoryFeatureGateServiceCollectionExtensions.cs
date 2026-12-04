using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Digihaven.Library.FeatureGate.Testing;

/// <summary>Replaces the feature gate of a service collection with an <see cref="InMemoryFeatureGate" />.</summary>
public static class InMemoryFeatureGateServiceCollectionExtensions
{
    /// <summary>
    ///     Registers an <see cref="InMemoryFeatureGate" /> as <see cref="IFeatureGate" /> (and as itself), replacing any
    ///     feature gate
    ///     already registered, e.g. by <c>AddFeatureGate</c> in the application under test.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Declares the features, e.g. <c>gate =&gt; gate.WithBoolean("NewCheckout", true)</c>.</param>
    /// <returns>The gate, to change features later in the test.</returns>
    public static InMemoryFeatureGate AddInMemoryFeatureGate(this IServiceCollection services,
        Action<InMemoryFeatureGate>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var gate = new InMemoryFeatureGate();
        configure?.Invoke(gate);

        services.RemoveAll<IFeatureGate>();
        services.RemoveAll<InMemoryFeatureGate>();
        services.AddSingleton(gate);
        services.AddSingleton<IFeatureGate>(gate);
        return gate;
    }
}
