using System.Net;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Remote;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Http;

/// <summary>
///     Built-in remote provider: one <c>GET {BaseUrl}/{Key}</c> per feature. The body is the raw JSON value.
///     404 means "no remote value" (appsettings applies); any other non-success status is a failure.
///     The client comes from <c>Http:Client</c>: the default client, a client declared with
///     <c>AddHttpClient(name, ...)</c>,
///     or an application client declared with <c>UseExistingHttpClient(name)</c>.
/// </summary>
internal sealed class HttpFeatureValueProvider : IFeatureValueProvider
{
    public const string ProviderName = BuiltInSources.Http;
    private readonly IHttpClientFactory _clientFactory;
    private readonly FeatureGateHttpClients _clients;

    public HttpFeatureValueProvider(IHttpClientFactory clientFactory, FeatureGateHttpClients clients)
    {
        ArgumentNullException.ThrowIfNull(clientFactory);
        ArgumentNullException.ThrowIfNull(clients);

        _clientFactory = clientFactory;
        _clients = clients;
    }

    public string Name => ProviderName;

    public async Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var baseUrl = request.HttpBaseUrl
                      ?? throw new FeatureGateException($"Feature '{request.FeatureName}' has no 'Http:BaseUrl'.");

        var client = _clientFactory.CreateClient(_clients.FactoryName(request.HttpClientName));
        using var response =
            await client.GetAsync(BuildUri(baseUrl, request.Key), cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static Uri BuildUri(Uri baseUrl, string key)
    {
        var root = baseUrl.AbsoluteUri.EndsWith('/') ? baseUrl : new Uri(baseUrl.AbsoluteUri + "/");
        return new Uri(root, Uri.EscapeDataString(key));
    }
}
