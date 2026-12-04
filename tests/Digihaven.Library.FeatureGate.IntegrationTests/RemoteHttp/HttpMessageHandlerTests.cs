using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.IntegrationTests.RemoteHttp;

/// <summary>Message handlers of the Http source: default client, named clients and clients reused from the application.</summary>
public sealed class HttpMessageHandlerTests : IAsyncLifetime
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

    private static Dictionary<string, string?> Config(string? pricingClient = "Partner")
    {
        return new Dictionary<string, string?>
        {
            ["FeatureGate:Settings:Http:BaseUrl"] = FakeRemoteServer.BaseUrl,
            ["FeatureGate:Settings:Polling:Enabled"] = "true",
            ["FeatureGate:Settings:Polling:Interval"] = "00:00:00.100",
            ["FeatureGate:Features:Search:Type"] = "Selector",
            ["FeatureGate:Features:Search:Value"] = "1",
            ["FeatureGate:Features:Search:Remote:Source"] = "Http",
            ["FeatureGate:Features:Search:Remote:Key"] = "search",
            ["FeatureGate:Features:Pricing:Type"] = "Selector",
            ["FeatureGate:Features:Pricing:Value"] = "1",
            ["FeatureGate:Features:Pricing:Remote:Source"] = "Http",
            ["FeatureGate:Features:Pricing:Remote:Key"] = "pricing",
            ["FeatureGate:Features:Pricing:Settings:Http:Client"] = pricingClient
        };
    }

    [Fact]
    public async Task DefaultClient_HandlerResolvedFromDi_AddsItsHeader()
    {
        _server.Respond("search", "2");
        _server.Respond("pricing", "2");
        using var host = await FeatureGateHost.StartAsync(
            Config(null),
            _server,
            s => s.AddSingleton(new ApiKeyStore("secret-key")),
            b => b.AddHttpClient(handlers => handlers.Add<ApiKeyHandler>()));

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "the remote value is applied");

        _server.LastHeader("search", "X-Api-Key").ShouldBe("secret-key");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TwoClients_EachFeatureUsesItsOwnPipeline()
    {
        _server.Respond("search", "2");
        _server.Respond("pricing", "3");
        using var host = await FeatureGateHost.StartAsync(
            Config(),
            _server,
            featureGateBuilder: b => b
                .AddHttpClient(handlers => handlers.Add(_ => new LabelHandler("default")))
                .AddHttpClient("Partner", handlers => handlers.Add(_ => new LabelHandler("partner"))));

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Search") == 2, "the default client is used");
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 3, "the Partner client is used");

        _server.LastHeader("search", LabelHandler.Header).ShouldBe("default");
        _server.LastHeader("pricing", LabelHandler.Header).ShouldBe("partner");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Pipeline_FollowsTheAddCalls_ThenConfigure()
    {
        _server.Respond("pricing", "2");
        using var host = await FeatureGateHost.StartAsync(
            Config(),
            _server,
            featureGateBuilder: b => b.AddHttpClient(
                "Partner",
                handlers => handlers.Add(_ => new LabelHandler("first")).Add(_ => new LabelHandler("second")),
                client => client.AddHttpMessageHandler(() => new LabelHandler("configured"))));

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 2, "the remote value is applied");

        _server.LastHeader("pricing", LabelHandler.Header).ShouldBe("first,second,configured");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ThrowingHandler_FallsBackToAppSettings_AndRecovers()
    {
        _server.Respond("pricing", "2");
        var breaker = new Breaker();
        using var host = await FeatureGateHost.StartAsync(
            Config(),
            _server,
            featureGateBuilder: b =>
                b.AddHttpClient("Partner", handlers => handlers.Add(_ => new BreakingHandler(breaker))));
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 2,
            "the remote value is applied first");

        breaker.Broken = true;
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 1,
            "a throwing handler falls back to appsettings");

        breaker.Broken = false;
        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 2, "the next poll recovers");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task HostStart_UndeclaredHttpClient_FailsFast()
    {
        using var host = FeatureGateHost.Build(c => c.AddInMemoryCollection(Config()), _server);

        var exception = await Should.ThrowAsync<InvalidFeatureDefinitionException>(() => host.StartAsync());

        exception.Message.ShouldContain("'Http:Client' 'Partner' is not registered");
    }

    [Fact]
    public async Task UseExistingHttpClient_UsesTheApplicationClientAsIs()
    {
        _server.Respond("pricing", "2");
        using var host = await FeatureGateHost.StartAsync(
            Config("Payments"),
            _server,
            s => s.AddHttpClient("Payments").AddHttpMessageHandler(() => new LabelHandler("application")),
            b => b
                .AddHttpClient(handlers => handlers.Add(_ => new LabelHandler("default")))
                .UseExistingHttpClient("Payments"));

        await FeatureGateHost.Eventually(() => host.Gate().GetSelector("Pricing") == 2,
            "the application client is used");

        _server.LastHeader("pricing", LabelHandler.Header).ShouldBe("application");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    internal sealed record ApiKeyStore(string Key);

    internal sealed class ApiKeyHandler(ApiKeyStore store) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            request.Headers.Add("X-Api-Key", store.Key);
            return base.SendAsync(request, cancellationToken);
        }
    }

    internal sealed class LabelHandler(string label) : DelegatingHandler
    {
        public const string Header = "X-Order";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            request.Headers.Add(Header, label);
            return base.SendAsync(request, cancellationToken);
        }
    }

    internal sealed class Breaker
    {
        public volatile bool Broken;
    }

    internal sealed class BreakingHandler(Breaker breaker) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return breaker.Broken
                ? throw new HttpRequestException("handler failure")
                : base.SendAsync(request, cancellationToken);
        }
    }
}
