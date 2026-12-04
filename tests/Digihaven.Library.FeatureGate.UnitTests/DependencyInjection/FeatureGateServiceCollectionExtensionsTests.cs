using Digihaven.Library.FeatureGate.Adapters.Driving.HealthChecks;
using Digihaven.Library.FeatureGate.Adapters.Driving.Hosting;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Digihaven.Library.FeatureGate.UnitTests.DependencyInjection;

public class FeatureGateServiceCollectionExtensionsTests
{
    private static readonly (string, string?)[] RemoteFeature =
    [
        ("FeatureGate:Settings:Http:BaseUrl", "https://config.local"),
        ("FeatureGate:Features:Search:Type", "Selector"),
        ("FeatureGate:Features:Search:Value", "1"),
        ("FeatureGate:Features:Search:Remote:Source", "Http"),
        ("FeatureGate:Features:Search:Remote:Key", "search")
    ];

    [Fact]
    public void AddFeatureGate_ResolvesSingletonReadingConfiguration()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build(
            ("FeatureGate:Features:ApiVersion:Type", "Selector"),
            ("FeatureGate:Features:ApiVersion:Value", "2")));

        using var provider = services.BuildServiceProvider();
        var gate = provider.GetRequiredService<IFeatureGate>();

        gate.ShouldBeSameAs(provider.GetRequiredService<IFeatureGate>());
        gate.GetSelector("ApiVersion").ShouldBe(2);
    }

    [Fact]
    public void AddFeatureGate_RegistersPollingHostedService()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build());

        services.ShouldContain(d =>
            d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(PollingBackgroundService));
    }

    [Fact]
    public void AddFeatureGate_InvalidConfiguration_FailsOnResolve()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build(("FeatureGate:Features:A:Type", "Nope")));

        using var provider = services.BuildServiceProvider();

        Should.Throw<InvalidFeatureDefinitionException>(() => provider.GetRequiredService<IFeatureGate>())
            .Message.ShouldContain("Feature 'A'");
    }

    [Fact]
    public void AddFeatureGate_HealthCheckEnabledOnRemoteFeature_RegistersHealthCheck()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build([
            .. RemoteFeature, ("FeatureGate:Settings:HealthCheck:Enabled", "true")
        ]));

        using var provider = services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;

        var registration = registrations.ShouldHaveSingleItem();
        registration.Name.ShouldBe(RemoteFreshnessHealthCheck.Name);
        registration.FailureStatus.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public void AddFeatureGate_HealthCheckNotEnabled_DoesNotRegisterHealthCheck()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build(RemoteFeature));

        services.ShouldNotContain(d => d.ServiceType == typeof(HealthCheckService));
    }

    [Fact]
    public void AddFeatureGate_HealthCheckEnabledOnlyForLocalFeature_DoesNotRegisterHealthCheck()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build(
            ("FeatureGate:Settings:HealthCheck:Enabled", "true"),
            ("FeatureGate:Features:A:Type", "Boolean"),
            ("FeatureGate:Features:A:Value", "true")));

        services.ShouldNotContain(d => d.ServiceType == typeof(HealthCheckService));
    }

    [Fact]
    public void AddFeatureGate_InvalidConfiguration_DoesNotRegisterHealthCheck()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build(("FeatureGate:Settings:HealthCheck:Enabled", "true"),
            ("FeatureGate:Features:A:Type", "Nope")));

        services.ShouldNotContain(d => d.ServiceType == typeof(HealthCheckService));
    }

    [Fact]
    public void AddFeatureGate_CalledTwice_RegistersOnce()
    {
        var services = new ServiceCollection();
        var first = services.AddFeatureGate(InMemoryConfiguration.Build());
        var count = services.Count;

        var second = services.AddFeatureGate(InMemoryConfiguration.Build());

        services.Count.ShouldBe(count);
        second.ShouldBeSameAs(first);
    }

    [Fact]
    public void AddFeatureGate_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() =>
            ((IServiceCollection)null!).AddFeatureGate(InMemoryConfiguration.Build()));
        Should.Throw<ArgumentNullException>(() => new ServiceCollection().AddFeatureGate(null!));
    }
}
