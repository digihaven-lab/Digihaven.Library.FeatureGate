using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.Testing;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.UnitTests.Testing;

public class InMemoryFeatureGateServiceCollectionExtensionsTests
{
    [Fact]
    public void AddInMemoryFeatureGate_ReplacesTheRealGate()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build(("FeatureGate:Features:NewCheckout:Type", "Boolean"),
            ("FeatureGate:Features:NewCheckout:Value", "false")));

        var gate = services.AddInMemoryFeatureGate(g => g.WithBoolean("NewCheckout", true));

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IFeatureGate>().ShouldBeSameAs(gate);
        provider.GetRequiredService<InMemoryFeatureGate>().ShouldBeSameAs(gate);
        provider.GetServices<IFeatureGate>().ShouldHaveSingleItem().IsEnabled("NewCheckout").ShouldBeTrue();
    }

    [Fact]
    public void AddInMemoryFeatureGate_Twice_KeepsOnlyTheLastGate()
    {
        var services = new ServiceCollection();
        services.AddInMemoryFeatureGate();

        var last = services.AddInMemoryFeatureGate();

        using var provider = services.BuildServiceProvider();
        provider.GetServices<IFeatureGate>().ShouldHaveSingleItem().ShouldBeSameAs(last);
        provider.GetServices<InMemoryFeatureGate>().ShouldHaveSingleItem().ShouldBeSameAs(last);
    }

    [Fact]
    public void AddInMemoryFeatureGate_NullServices_Throws()
    {
        Should.Throw<ArgumentNullException>(() => ((IServiceCollection)null!).AddInMemoryFeatureGate());
    }
}
