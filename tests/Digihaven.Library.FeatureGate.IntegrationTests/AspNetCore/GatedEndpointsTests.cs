using System.Net;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.AspNetCore;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.IntegrationTests.AspNetCore;

/// <summary>[FeatureGate] and .RequireFeature(...) in a real ASP.NET Core application, served by TestServer.</summary>
public sealed class GatedEndpointsTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FeatureGate:Features:NewCheckout:Type"] = "Boolean",
            ["FeatureGate:Features:NewCheckout:Value"] = "true",
            ["FeatureGate:Features:Legacy:Type"] = "Boolean",
            ["FeatureGate:Features:Legacy:Value"] = "false",
            ["FeatureGate:Features:NewSearch:Type"] = "StickyPercentage",
            ["FeatureGate:Features:NewSearch:Value"] = "50"
        });
        builder.Services.AddFeatureGate(builder.Configuration);
        builder.Services.AddFeatureGateAspNetCore(o =>
            o.KeyResolver = context => context.Request.Headers["X-User"].FirstOrDefault());
        builder.Services.AddControllers().AddApplicationPart(typeof(GatedController).Assembly);

        _app = builder.Build();
        _app.MapControllers();
        _app.MapGet("/minimal/checkout", () => "checkout").RequireFeature("NewCheckout");
        _app.MapGet("/minimal/legacy", () => "legacy").RequireFeature("Legacy");
        _app.MapGet("/minimal/search", () => "search").RequireFeature("NewSearch");
        var group = _app.MapGroup("/group").RequireFeature("Legacy");
        group.MapGet("/one", () => "one");

        await _app.StartAsync(TestContext.Current.CancellationToken);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("/mvc/checkout", HttpStatusCode.OK)]
    [InlineData("/mvc/legacy", HttpStatusCode.NotFound)]
    [InlineData("/mvc/legacy/on-controller", HttpStatusCode.NotFound)]
    [InlineData("/minimal/checkout", HttpStatusCode.OK)]
    [InlineData("/minimal/legacy", HttpStatusCode.NotFound)]
    [InlineData("/group/one", HttpStatusCode.NotFound)]
    public async Task Request_IsServedOnlyWhenTheFeatureIsEnabled(string path, HttpStatusCode expected)
    {
        using var response =
            await _client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task StickyFeature_UsesTheKeyOfTheRequest()
    {
        // Find a user the 50% rollout enables and one it doesn't, then check the endpoint agrees, request after request.
        var gate = _app.Services.GetRequiredService<IFeatureGate>();
        var users = Enumerable.Range(0, 50).Select(i => $"user-{i}").ToList();
        var enabled = users.First(u => gate.IsEnabled("NewSearch", u));
        var disabled = users.First(u => !gate.IsEnabled("NewSearch", u));

        (await GetSearchAs(enabled)).ShouldBe(HttpStatusCode.OK);
        (await GetSearchAs(enabled)).ShouldBe(HttpStatusCode.OK);
        (await GetSearchAs(disabled)).ShouldBe(HttpStatusCode.NotFound);
        (await GetSearchAs(null)).ShouldBe(HttpStatusCode.NotFound); // no key: a sticky feature counts as disabled
    }

    private async Task<HttpStatusCode> GetSearchAs(string? user)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/minimal/search");
        if (user is not null)
        {
            request.Headers.Add("X-User", user);
        }

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}

[ApiController]
[Route("mvc")]
public sealed class GatedController : ControllerBase
{
    [HttpGet("checkout")]
    [FeatureGate("NewCheckout")]
    public string Checkout()
    {
        return "checkout";
    }

    [HttpGet("legacy")]
    [FeatureGate("NewCheckout")]
    [FeatureGate("Legacy")] // every attribute applies
    public string Legacy()
    {
        return "legacy";
    }
}

[ApiController]
[Route("mvc/legacy/on-controller")]
[FeatureGate("Legacy")]
public sealed class GatedLegacyController : ControllerBase
{
    [HttpGet]
    public string Get()
    {
        return "legacy";
    }
}
