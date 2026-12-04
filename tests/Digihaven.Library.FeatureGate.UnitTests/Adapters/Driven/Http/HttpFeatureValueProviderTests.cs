using System.Net;
using Digihaven.Library.FeatureGate.Adapters.Driven.Http;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Http;

public class HttpFeatureValueProviderTests
{
    private static RemoteValueRequest Request(string key = "search-version",
        string? baseUrl = "https://config.local/features", string? client = null)
    {
        return new RemoteValueRequest("Search", key, FeatureType.Selector, baseUrl is null ? null : new Uri(baseUrl),
            httpClientName: client);
    }

    private static (HttpFeatureValueProvider Provider, StubHandler Handler, IHttpClientFactory Factory) Create(
        HttpStatusCode status,
        string body = "",
        FeatureGateHttpClients? clients = null)
    {
        var handler = new StubHandler(status, body);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, false));
        return (new HttpFeatureValueProvider(factory, clients ?? new FeatureGateHttpClients()), handler, factory);
    }

    [Fact]
    public async Task FetchAsync_Ok_ReturnsBodyFromGetBaseUrlSlashKey()
    {
        var (provider, handler, factory) = Create(HttpStatusCode.OK, "2");

        var payload = await provider.FetchAsync(Request(), CancellationToken.None);

        payload.ShouldBe("2");
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Get);
        handler.LastRequest.RequestUri.ShouldBe(new Uri("https://config.local/features/search-version"));
        provider.Name.ShouldBe("Http");
        factory.Received(1).CreateClient("Digihaven.Library.FeatureGate");
    }

    [Fact]
    public async Task FetchAsync_OwnedClient_UsesThePrefixedFactoryName()
    {
        var clients = new FeatureGateHttpClients();
        clients.DeclareOwned("Partner");
        var (provider, _, factory) = Create(HttpStatusCode.OK, "2", clients);

        await provider.FetchAsync(Request(client: "partner"), CancellationToken.None);

        factory.Received(1).CreateClient("Digihaven.Library.FeatureGate:Partner");
    }

    [Fact]
    public async Task FetchAsync_SharedClient_UsesTheApplicationName()
    {
        var clients = new FeatureGateHttpClients();
        clients.DeclareShared("Payments");
        var (provider, _, factory) = Create(HttpStatusCode.OK, "2", clients);

        await provider.FetchAsync(Request(client: "Payments"), CancellationToken.None);

        factory.Received(1).CreateClient("Payments");
    }

    [Fact]
    public async Task FetchAsync_UndeclaredClient_Throws()
    {
        var (provider, _, _) = Create(HttpStatusCode.OK, "2");

        (await Should.ThrowAsync<FeatureGateException>(() =>
                provider.FetchAsync(Request(client: "Partner"), CancellationToken.None)))
            .Message.ShouldContain("'Partner' is not declared");
    }

    [Fact]
    public async Task FetchAsync_NotFound_ReturnsNull()
    {
        var (provider, _, _) = Create(HttpStatusCode.NotFound);

        (await provider.FetchAsync(Request(), CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task FetchAsync_ServerError_Throws()
    {
        var (provider, _, _) = Create(HttpStatusCode.InternalServerError);

        await Should.ThrowAsync<HttpRequestException>(() => provider.FetchAsync(Request(), CancellationToken.None));
    }

    [Fact]
    public async Task FetchAsync_NoBaseUrl_Throws()
    {
        var (provider, _, _) = Create(HttpStatusCode.OK);

        (await Should.ThrowAsync<FeatureGateException>(() =>
                provider.FetchAsync(Request(baseUrl: null), CancellationToken.None)))
            .Message.ShouldContain("has no 'Http:BaseUrl'");
    }

    [Fact]
    public async Task FetchAsync_NullRequest_Throws()
    {
        var (provider, _, _) = Create(HttpStatusCode.OK);

        await Should.ThrowAsync<ArgumentNullException>(() => provider.FetchAsync(null!, CancellationToken.None));
    }

    [Theory]
    [InlineData("https://config.local/features", "a", "https://config.local/features/a")]
    [InlineData("https://config.local/features/", "a", "https://config.local/features/a")]
    [InlineData("https://config.local", "a b/c", "https://config.local/a%20b%2Fc")]
    public void BuildUri_AppendsEscapedKey(string baseUrl, string key, string expected)
    {
        HttpFeatureValueProvider.BuildUri(new Uri(baseUrl), key).AbsoluteUri.ShouldBe(expected);
    }

    [Fact]
    public void Constructor_NullFactory_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new HttpFeatureValueProvider(null!, new FeatureGateHttpClients()));
        Should.Throw<ArgumentNullException>(() =>
            new HttpFeatureValueProvider(Substitute.For<IHttpClientFactory>(), null!));
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
