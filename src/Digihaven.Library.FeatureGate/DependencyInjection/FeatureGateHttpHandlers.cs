using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Digihaven.Library.FeatureGate.DependencyInjection;

/// <summary>
///     The message handlers of one HTTP client, declared in a single <c>AddHttpClient</c> call.
///     The order of the <c>Add</c> calls is the order of the pipeline, the first one being the outermost.
/// </summary>
public sealed class FeatureGateHttpHandlers
{
    private readonly IHttpClientBuilder _client;

    internal FeatureGateHttpHandlers(IHttpClientBuilder client)
    {
        _client = client;
    }

    /// <summary>
    ///     Adds a handler resolved from dependency injection. It is registered as transient if it isn't registered yet.
    ///     Handlers are pooled by <c>IHttpClientFactory</c>: they must not be singletons nor keep scoped state.
    /// </summary>
    public FeatureGateHttpHandlers Add<THandler>()
        where THandler : DelegatingHandler
    {
        _client.Services.TryAddTransient<THandler>();
        _client.AddHttpMessageHandler<THandler>();
        return this;
    }

    /// <summary>Adds a handler built by <paramref name="factory" />, which must return a new instance on each call.</summary>
    public FeatureGateHttpHandlers Add(Func<IServiceProvider, DelegatingHandler> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        _client.AddHttpMessageHandler(factory);
        return this;
    }
}
