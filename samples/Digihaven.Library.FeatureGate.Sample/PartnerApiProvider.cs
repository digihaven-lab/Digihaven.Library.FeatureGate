using System.Net;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;

namespace Digihaven.Library.FeatureGate.Sample;

/// <summary>
///     A custom remote source (<c>"Remote": { "Source": "PartnerApi" }</c>) for an API the built-in Http source can't
///     call:
///     <c>GET v2/flags?name={key}</c> returning an envelope <c>{ "name": ..., "json": ... }</c>.
///     It injects <see cref="IHttpClientFactory" />, not a typed HttpClient: providers are singletons, and an injected
///     HttpClient
///     would be kept for the whole life of the application (no handler renewal, no DNS refresh).
/// </summary>
internal sealed class PartnerApiProvider(IHttpClientFactory factory) : IFeatureValueProvider
{
    public const string ClientName = "PartnerApi";

    public string Name => "PartnerApi";

    public async Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
    {
        var client = factory.CreateClient(ClientName);
        using var response =
            await client.GetAsync(new Uri($"v2/flags?name={Uri.EscapeDataString(request.Key)}", UriKind.Relative),
                cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null; // no value: the appsettings value applies
        }

        response.EnsureSuccessStatusCode();
        var flag = await response.Content.ReadFromJsonAsync<PartnerFlag>(cancellationToken);
        return flag?.Json;
    }

    internal sealed record PartnerFlag(string Name, string Json);
}
