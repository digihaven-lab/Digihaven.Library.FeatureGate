using System.Net.Http.Headers;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.IntegrationTests.RemoteCustom;

/// <summary>
///     The README recipe for an HTTP API with its own call logic: a custom provider injecting IHttpClientFactory and using
///     a client
///     of the application (with its own handler). A typed HttpClient is not injected: providers are singletons.
/// </summary>
public sealed class CustomHttpProviderTests : IAsyncLifetime
{
    private FakeRemoteServer _server = null!;

    public async ValueTask InitializeAsync()
    {
        _server = await FakeRemoteServer.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task CustomProvider_UsesAnApplicationClientThroughIHttpClientFactory()
    {
        _server.Respond("v2-theme", "\"dark\"");
        var config = new Dictionary<string, string?>
        {
            ["FeatureGate:Settings:Polling:Enabled"] = "true",
            ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
            ["FeatureGate:Features:Theme:Type"] = "StringSelector",
            ["FeatureGate:Features:Theme:Value"] = "light",
            ["FeatureGate:Features:Theme:Remote:Source"] = "PartnerApi",
            ["FeatureGate:Features:Theme:Remote:Key"] = "theme"
        };

        using var host = await FeatureGateHost.StartAsync(
            config,
            _server,
            s => s.AddHttpClient(PartnerApiProvider.ClientName).AddHttpMessageHandler(() => new PartnerAuthHandler()),
            b => b.AddRemoteProvider<PartnerApiProvider>());

        await FeatureGateHost.Eventually(() => host.Gate().GetStringSelector("Theme") == "dark",
            "the custom provider value is applied");

        _server.LastHeader("v2-theme", "Authorization").ShouldBe("Bearer partner-token");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    internal sealed class PartnerApiProvider(IHttpClientFactory factory) : IFeatureValueProvider
    {
        public const string ClientName = "PartnerApi";

        public string Name => "PartnerApi";

        public async Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
        {
            var client = factory.CreateClient(ClientName);
            return await client.GetStringAsync(new Uri($"{FakeRemoteServer.BaseUrl}/v2-{request.Key}"),
                cancellationToken);
        }
    }

    internal sealed class PartnerAuthHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "partner-token");
            return base.SendAsync(request, cancellationToken);
        }
    }
}
