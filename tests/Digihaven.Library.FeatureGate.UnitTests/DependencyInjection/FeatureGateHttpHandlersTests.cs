using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.UnitTests.DependencyInjection;

public class FeatureGateHttpHandlersTests
{
    private const string ClientName = "test";

    private static async Task<IReadOnlyList<string>> SendAsync(ServiceCollection services)
    {
        var terminal = new TerminalHandler();
        services.AddHttpClient(ClientName).ConfigurePrimaryHttpMessageHandler(() => terminal);
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);
        using var response = await client.GetAsync(new Uri("http://flags.local/a"));
        return terminal.Order;
    }

    [Fact]
    public async Task Add_KeepsTheOrderOfTheCalls_OutermostFirst()
    {
        var services = new ServiceCollection();
        var handlers = new FeatureGateHttpHandlers(services.AddHttpClient(ClientName));

        handlers.Add<SecondHandler>().Add(_ => new FactoryHandler("factory")).Add<FirstHandler>()
            .ShouldBeSameAs(handlers);

        (await SendAsync(services)).ShouldBe(["second", "factory", "first"]);
    }

    [Fact]
    public void AddOfT_RegistersTheHandlerAsTransient_UnlessAlreadyRegistered()
    {
        var services = new ServiceCollection();
        services.AddScoped<SecondHandler>();
        var handlers = new FeatureGateHttpHandlers(services.AddHttpClient(ClientName));

        handlers.Add<FirstHandler>().Add<FirstHandler>().Add<SecondHandler>();

        services.Where(d => d.ServiceType == typeof(FirstHandler)).ShouldHaveSingleItem().Lifetime
            .ShouldBe(ServiceLifetime.Transient);
        services.Where(d => d.ServiceType == typeof(SecondHandler)).ShouldHaveSingleItem().Lifetime
            .ShouldBe(ServiceLifetime.Scoped);
    }

    [Fact]
    public void Add_NullFactory_Throws()
    {
        var handlers = new FeatureGateHttpHandlers(new ServiceCollection().AddHttpClient(ClientName));

        Should.Throw<ArgumentNullException>(() => handlers.Add(null!));
    }
}
