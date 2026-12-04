using System.Data.Common;
using Digihaven.Library.FeatureGate.Adapters.Driven.Database;
using Digihaven.Library.FeatureGate.Adapters.Driven.Http;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Digihaven.Library.FeatureGate.DependencyInjection;

/// <summary>
///     Returned by <c>AddFeatureGate</c> to plug remote providers and declare the HTTP clients of the <c>Http</c>
///     source.
/// </summary>
public sealed class FeatureGateBuilder
{
    private DbProviderFactory? _databaseFactory;

    internal FeatureGateBuilder(IServiceCollection services, IConfiguration configuration,
        FeatureGateHttpClients httpClients)
    {
        Services = services;
        Configuration = configuration;
        HttpClients = httpClients;
    }

    /// <summary>The service collection.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The HTTP clients declared so far.</summary>
    internal FeatureGateHttpClients HttpClients { get; }

    /// <summary>The root configuration given to <c>AddFeatureGate</c> (holds <c>ConnectionStrings</c>).</summary>
    internal IConfiguration Configuration { get; }

    /// <summary>
    ///     Declares the <b>default</b> HTTP client, used by every <c>Http</c> feature that doesn't choose another one with
    ///     <c>Http:Client</c>. All its handlers are declared here, in pipeline order (the first one is the outermost).
    /// </summary>
    /// <param name="handlers">The message handlers, e.g. <c>h =&gt; h.Add&lt;ApiKeyHandler&gt;()</c>.</param>
    /// <param name="configure">
    ///     Optional access to the underlying <see cref="IHttpClientBuilder" /> (resilience, primary handler...). It runs after
    ///     <paramref name="handlers" />, so the handlers it adds run inside them.
    /// </param>
    /// <exception cref="InvalidOperationException">The default client is already declared.</exception>
    public FeatureGateBuilder AddHttpClient(Action<FeatureGateHttpHandlers> handlers,
        Action<IHttpClientBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(handlers);

        HttpClients.DeclareDefault();
        return Configure(FeatureGateHttpClients.DefaultFactoryName, handlers, configure);
    }

    /// <summary>
    ///     Declares a <b>named</b> HTTP client, chosen by features with
    ///     <c>"Http": { "Client": "<paramref name="name" />" }</c>
    ///     (in the feature <c>Settings</c> or in <c>FeatureGate:Settings</c>). All its handlers are declared here, in pipeline
    ///     order (the first one is the outermost). It doesn't inherit the handlers of the default client.
    /// </summary>
    /// <param name="name">The client name, case-insensitive.</param>
    /// <param name="handlers">
    ///     The message handlers, e.g.
    ///     <c>h =&gt; h.Add&lt;PartnerAuthHandler&gt;().Add&lt;TracingHandler&gt;()</c>.
    /// </param>
    /// <param name="configure">
    ///     Optional access to the underlying <see cref="IHttpClientBuilder" /> (resilience, primary handler...). It runs after
    ///     <paramref name="handlers" />, so the handlers it adds run inside them.
    /// </param>
    /// <exception cref="InvalidOperationException">A client with this name is already declared.</exception>
    public FeatureGateBuilder AddHttpClient(string name, Action<FeatureGateHttpHandlers> handlers,
        Action<IHttpClientBuilder>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(handlers);

        return Configure(HttpClients.DeclareOwned(name), handlers, configure);
    }

    /// <summary>
    ///     Lets features use an HTTP client the application already registered with <c>services.AddHttpClient(name)</c>, as
    ///     is:
    ///     the feature gate adds no handler nor configuration to it. Features choose it with
    ///     <c>"Http": { "Client": "<paramref name="name" />" }</c>.
    ///     The URL always comes from <c>Http:BaseUrl</c>, so the client's <c>BaseAddress</c> is ignored.
    /// </summary>
    /// <param name="name">The name used by the application, spelled exactly the same.</param>
    /// <exception cref="InvalidOperationException">The name is already declared with <c>AddHttpClient</c>.</exception>
    public FeatureGateBuilder UseExistingHttpClient(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        HttpClients.DeclareShared(name);
        return this;
    }

    /// <summary>
    ///     Registers a remote provider (for instance a database provider). Features use it through
    ///     <c>Remote:Source</c> equal to <see cref="IFeatureValueProvider.Name" />.
    /// </summary>
    public FeatureGateBuilder AddRemoteProvider<TProvider>()
        where TProvider : class, IFeatureValueProvider
    {
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IFeatureValueProvider, TProvider>());
        return this;
    }

    /// <summary>
    ///     Registers the built-in <c>Database</c> remote provider (ADO.NET). Features use it through <c>Remote:Source</c>
    ///     equal to
    ///     <c>Database</c>, with the connection and query taken from the <c>Database</c> settings.
    /// </summary>
    /// <param name="factory">
    ///     The ADO.NET provider factory of your database, e.g. <c>SqlClientFactory.Instance</c>, <c>NpgsqlFactory.Instance</c>
    ///     or <c>SqliteFactory.Instance</c>.
    /// </param>
    /// <exception cref="InvalidOperationException">A different factory is already registered.</exception>
    public FeatureGateBuilder AddDatabaseProvider(DbProviderFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        if (_databaseFactory is not null)
        {
            return ReferenceEquals(_databaseFactory, factory)
                ? this
                : throw new InvalidOperationException(
                    $"A database provider is already registered with '{_databaseFactory.GetType().Name}'. Only one database factory is supported; "
                    + "implement IFeatureValueProvider for another database.");
        }

        _databaseFactory = factory;
        Services.AddSingleton<IFeatureValueProvider>(new DatabaseFeatureValueProvider(factory, Configuration));
        return this;
    }

    private FeatureGateBuilder Configure(string factoryName, Action<FeatureGateHttpHandlers> handlers,
        Action<IHttpClientBuilder>? configure)
    {
        var client = Services.AddHttpClient(factoryName);
        handlers(new FeatureGateHttpHandlers(client));
        configure?.Invoke(client);
        return this;
    }
}
