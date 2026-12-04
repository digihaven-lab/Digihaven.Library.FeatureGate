using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.AspNetCore;

/// <summary>Configures <c>[FeatureGate]</c> and <c>.RequireFeature(...)</c>.</summary>
public static class FeatureGateAspNetCoreServiceCollectionExtensions
{
    /// <summary>
    ///     Configures how gated endpoints evaluate features (the key of sticky features) and answer when one is disabled.
    ///     Optional: without it, there is no key and a disabled feature answers 404.
    /// </summary>
    /// <param name="services">The service collection, where <c>AddFeatureGate</c> registers the feature gate.</param>
    /// <param name="configure">Sets the options, e.g. <c>o =&gt; o.KeyResolver = c =&gt; c.User.Identity?.Name</c>.</param>
    public static IServiceCollection AddFeatureGateAspNetCore(this IServiceCollection services,
        Action<FeatureGateAspNetCoreOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = services.AddOptions<FeatureGateAspNetCoreOptions>();
        if (configure is not null)
        {
            options.Configure(configure);
        }

        return services;
    }
}
