using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;

/// <summary>Builds a real generic host using the feature gate exactly as an application would.</summary>
internal static class FeatureGateHost
{
    public static IHost Build(
        Action<IConfigurationBuilder> configure,
        FakeRemoteServer? server = null,
        Action<IServiceCollection>? services = null,
        Action<FeatureGateBuilder>? featureGateBuilder = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        configure(builder.Configuration);
        builder.Logging.ClearProviders();

        var featureGate = builder.Services.AddFeatureGate(builder.Configuration);
        if (server is not null)
        {
            // Every HTTP client (default, named, or reused from the application) talks to the in-process server.
            builder.Services.ConfigureHttpClientDefaults(client =>
                client.ConfigurePrimaryHttpMessageHandler(server.CreateHandler));
        }

        featureGateBuilder?.Invoke(featureGate);

        services?.Invoke(builder.Services);
        return builder.Build();
    }

    public static async Task<IHost> StartAsync(
        IDictionary<string, string?> configuration,
        FakeRemoteServer? server = null,
        Action<IServiceCollection>? services = null,
        Action<FeatureGateBuilder>? featureGateBuilder = null)
    {
        var host = Build(c => c.AddInMemoryCollection(configuration), server, services, featureGateBuilder);
        await host.StartAsync();
        return host;
    }

    public static IFeatureGate Gate(this IHost host)
    {
        return host.Services.GetRequiredService<IFeatureGate>();
    }

    /// <summary>Waits until <paramref name="condition" /> holds; fails after <paramref name="timeout" /> (default 10s).</summary>
    public static async Task Eventually(Func<bool> condition, string because, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new ShouldAssertException($"Condition not met in time: {because}");
            }

            await Task.Delay(25);
        }
    }
}
