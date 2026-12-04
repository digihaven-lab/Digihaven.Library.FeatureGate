using System.Data.Common;
using Digihaven.Library.FeatureGate.Adapters.Driven.Database;
using Digihaven.Library.FeatureGate.Adapters.Driven.Http;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.DependencyInjection;

public class FeatureGateBuilderTests
{
    [Fact]
    public void AddRemoteProvider_RegistersProviderAsSingleton()
    {
        var services = new ServiceCollection();
        var builder = services.AddFeatureGate(InMemoryConfiguration.Build());

        builder.AddRemoteProvider<CustomProvider>().AddRemoteProvider<CustomProvider>().ShouldBeSameAs(builder);

        using var provider = services.BuildServiceProvider();
        provider.GetServices<IFeatureValueProvider>().Select(p => p.Name).ShouldBe(["Http", "Custom"]);
    }

    [Fact]
    public void Services_IsTheServiceCollection()
    {
        var services = new ServiceCollection();

        services.AddFeatureGate(InMemoryConfiguration.Build()).Services.ShouldBeSameAs(services);
    }

    [Fact]
    public void AddDatabaseProvider_RegistersTheDatabaseProviderOnce()
    {
        var services = new ServiceCollection();
        var builder = services.AddFeatureGate(InMemoryConfiguration.Build());

        builder.AddDatabaseProvider(SqliteFactory.Instance).AddDatabaseProvider(SqliteFactory.Instance)
            .ShouldBeSameAs(builder);

        using var provider = services.BuildServiceProvider();
        provider.GetServices<IFeatureValueProvider>().Select(p => p.Name).ShouldBe(["Http", "Database"]);
        provider.GetServices<IFeatureValueProvider>().Last().ShouldBeOfType<DatabaseFeatureValueProvider>();
    }

    [Fact]
    public void AddDatabaseProvider_DifferentFactory_Throws()
    {
        var builder = new ServiceCollection().AddFeatureGate(InMemoryConfiguration.Build())
            .AddDatabaseProvider(SqliteFactory.Instance);

        Should.Throw<InvalidOperationException>(() => builder.AddDatabaseProvider(Substitute.For<DbProviderFactory>()))
            .Message.ShouldContain("already registered");
    }

    [Fact]
    public void AddDatabaseProvider_Null_Throws()
    {
        var builder = new ServiceCollection().AddFeatureGate(InMemoryConfiguration.Build());

        Should.Throw<ArgumentNullException>(() => builder.AddDatabaseProvider(null!));
    }

    private static async Task<IReadOnlyList<string>> SendThroughAsync(IServiceCollection services, string factoryName,
        TerminalHandler terminal)
    {
        services.AddHttpClient(factoryName).ConfigurePrimaryHttpMessageHandler(() => terminal);
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(factoryName);
        using var response = await client.GetAsync(new Uri("http://flags.local/a"));
        return terminal.Order;
    }

    [Fact]
    public async Task AddHttpClient_Default_AddsHandlersInOrderThenConfigure()
    {
        var services = new ServiceCollection();
        var builder = services.AddFeatureGate(InMemoryConfiguration.Build());
        var configured = false;

        builder.AddHttpClient(
            handlers => handlers.Add<FirstHandler>().Add(_ => new FactoryHandler("factory")).Add<SecondHandler>(),
            client =>
            {
                configured = true;
                client.Name.ShouldBe(FeatureGateHttpClients.DefaultFactoryName);
                client.AddHttpMessageHandler<ConfiguredHandler>();
            }).ShouldBeSameAs(builder);
        services.AddTransient<ConfiguredHandler>();

        var order = await SendThroughAsync(services, FeatureGateHttpClients.DefaultFactoryName, new TerminalHandler());

        configured.ShouldBeTrue();
        order.ShouldBe(["first", "factory", "second", "configured"]);
        builder.HttpClients.IsDefaultDeclared.ShouldBeTrue();
    }

    [Fact]
    public async Task AddHttpClient_Named_UsesThePrefixedClientAndDoesNotInheritTheDefaultHandlers()
    {
        var services = new ServiceCollection();
        services.AddFeatureGate(InMemoryConfiguration.Build())
            .AddHttpClient(handlers => handlers.Add<FirstHandler>())
            .AddHttpClient("Partner", handlers => handlers.Add<SecondHandler>());

        var order = await SendThroughAsync(services, "Digihaven.Library.FeatureGate:Partner", new TerminalHandler());

        order.ShouldBe(["second"]);
    }

    [Fact]
    public void AddHttpClient_RegistersHandlerTypesAsTransientOnce()
    {
        var services = new ServiceCollection();
        services.AddScoped<SecondHandler>();

        services.AddFeatureGate(InMemoryConfiguration.Build())
            .AddHttpClient(handlers => handlers.Add<FirstHandler>().Add<SecondHandler>())
            .AddHttpClient("Partner", handlers => handlers.Add<FirstHandler>());

        services.Where(d => d.ServiceType == typeof(FirstHandler)).ShouldHaveSingleItem().Lifetime
            .ShouldBe(ServiceLifetime.Transient);
        services.Where(d => d.ServiceType == typeof(SecondHandler)).ShouldHaveSingleItem().Lifetime
            .ShouldBe(ServiceLifetime.Scoped);
    }

    [Fact]
    public void AddHttpClient_DeclaredTwice_Throws()
    {
        var builder = new ServiceCollection().AddFeatureGate(InMemoryConfiguration.Build())
            .AddHttpClient(_ => { })
            .AddHttpClient("Partner", _ => { });

        Should.Throw<InvalidOperationException>(() => builder.AddHttpClient(_ => { })).Message
            .ShouldContain("single AddHttpClient call");
        Should.Throw<InvalidOperationException>(() => builder.AddHttpClient("partner", _ => { })).Message
            .ShouldContain("single AddHttpClient call");
    }

    [Fact]
    public void UseExistingHttpClient_DeclaresASharedClient_AndIsIdempotent()
    {
        var builder = new ServiceCollection().AddFeatureGate(InMemoryConfiguration.Build());

        builder.UseExistingHttpClient("Payments").UseExistingHttpClient("payments").ShouldBeSameAs(builder);

        builder.HttpClients.Names.ShouldBe(["Payments"]);
        builder.HttpClients.FactoryName("PAYMENTS").ShouldBe("Payments");
    }

    [Fact]
    public void AddHttpClientAndUseExistingHttpClient_SameName_Throw()
    {
        var builder = new ServiceCollection().AddFeatureGate(InMemoryConfiguration.Build())
            .AddHttpClient("Partner", _ => { })
            .UseExistingHttpClient("Payments");

        Should.Throw<InvalidOperationException>(() => builder.UseExistingHttpClient("Partner")).Message
            .ShouldContain("not both");
        Should.Throw<InvalidOperationException>(() => builder.AddHttpClient("Payments", _ => { })).Message
            .ShouldContain("not both");
    }

    [Fact]
    public void HttpClientMethods_InvalidArguments_Throw()
    {
        var builder = new ServiceCollection().AddFeatureGate(InMemoryConfiguration.Build());

        Should.Throw<ArgumentNullException>(() => builder.AddHttpClient(null!));
        Should.Throw<ArgumentNullException>(() => builder.AddHttpClient("Partner", null!));
        Should.Throw<ArgumentException>(() => builder.AddHttpClient(" ", _ => { }));
        Should.Throw<ArgumentException>(() => builder.UseExistingHttpClient(""));
        Should.Throw<ArgumentNullException>(() => builder.UseExistingHttpClient(null!));
        builder.HttpClients.IsDefaultDeclared.ShouldBeFalse();
        builder.HttpClients.Names.ShouldBeEmpty();
    }

    private sealed class CustomProvider : IFeatureValueProvider
    {
        public string Name => "Custom";

        public Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult<string?>(null);
        }
    }
}
