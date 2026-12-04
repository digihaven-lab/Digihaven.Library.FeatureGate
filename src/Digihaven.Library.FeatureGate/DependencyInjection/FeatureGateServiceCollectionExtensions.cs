using Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;
using Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;
using Digihaven.Library.FeatureGate.Adapters.Driven.Http;
using Digihaven.Library.FeatureGate.Adapters.Driven.Randomness;
using Digihaven.Library.FeatureGate.Adapters.Driven.Serialization;
using Digihaven.Library.FeatureGate.Adapters.Driving.HealthChecks;
using Digihaven.Library.FeatureGate.Adapters.Driving.Hosting;
using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

// Lives in the library's own namespace, like every other type: callers add 'using Digihaven.Library.FeatureGate.DependencyInjection;'.
namespace Digihaven.Library.FeatureGate.DependencyInjection;

/// <summary>Registers the feature gate.</summary>
public static class FeatureGateServiceCollectionExtensions
{
    /// <summary>
    ///     Registers <see cref="IFeatureGate" /> as a singleton, reading the <c>FeatureGate</c> section of
    ///     <paramref name="configuration" /> through <c>IOptionsMonitor</c> (hot reload), the built-in <c>Http</c> provider,
    ///     the polling hosted service and, when a remote feature enables it, the <c>FeatureGate</c> health check.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration (root), containing the <c>FeatureGate</c> section.</param>
    public static FeatureGateBuilder AddFeatureGate(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // Calling AddFeatureGate twice must not duplicate providers, options setups or HTTP client registrations.
        if (services.FirstOrDefault(d => d.ServiceType == typeof(FeatureGateBuilder))?.ImplementationInstance is
            FeatureGateBuilder existing)
        {
            return existing;
        }

        var section = configuration.GetSection(FeatureGateConfigurationReader.SectionName);
        // The default client always exists (without any handler) so that Http features work without AddHttpClient.
        services.AddHttpClient(FeatureGateHttpClients.DefaultFactoryName);
        var httpClients = new FeatureGateHttpClients();
        var builder = new FeatureGateBuilder(services, configuration, httpClients);
        services.AddSingleton(builder);
        services.AddSingleton(httpClients);

        services.AddOptions();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IRandomSource, SystemRandomSource>();
        services.TryAddSingleton<FeatureGateInstruments>();
        services.TryAddSingleton<IFeatureGateDiagnostics, LoggingFeatureGateDiagnostics>();
        services.AddSingleton<IConfigureOptions<FeatureGateOptions>>(sp => new FeatureGateOptionsSetup(
            section,
            sp.GetServices<IFeatureValueProvider>(),
            configuration,
            () => sp.GetRequiredService<FeatureGateHttpClients>().Names));
        services.AddSingleton<IOptionsChangeTokenSource<FeatureGateOptions>>(
            new ConfigurationChangeTokenSource<FeatureGateOptions>(section));

        services.TryAddSingleton<IFeatureCatalogSource, OptionsFeatureCatalogSource>();
        services.TryAddSingleton<FeatureSnapshotStore>();
        services.TryAddSingleton<FeatureExpiryMonitor>();
        services.TryAddSingleton<IFeatureGate, FeatureGateService>();

        services.TryAddSingleton<IRemoteValueParser, JsonRemoteValueParser>();
        services.TryAddSingleton<RemoteFreshnessTracker>();
        services.TryAddSingleton<RefreshRemoteValue>();
        services.TryAddSingleton<RemotePollingCoordinator>();
        services.AddHostedService<PollingBackgroundService>();

        services.AddSingleton<IFeatureValueProvider, HttpFeatureValueProvider>();

        if (IsHealthCheckRequested(section))
        {
            services.AddHealthChecks().AddCheck<RemoteFreshnessHealthCheck>(
                RemoteFreshnessHealthCheck.Name,
                HealthStatus.Degraded,
                ["featuregate"]);
        }

        return builder;
    }

    /// <summary>The health check is registered only if at least one remote feature has an effective HealthCheck:Enabled.</summary>
    private static bool IsHealthCheckRequested(IConfiguration section)
    {
        try
        {
            return FeatureGateConfigurationReader
                .Read(section, null)
                .Features
                .Any(f => f.IsRemote && f.Settings.HealthCheck.Enabled);
        }
        catch (InvalidFeatureDefinitionException)
        {
            // The configuration error is reported when the feature gate starts.
            return false;
        }
    }
}
