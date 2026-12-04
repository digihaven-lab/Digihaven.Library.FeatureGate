using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;

namespace Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;

/// <summary>Real in-process HTTP server (TestServer) answering <c>GET /flags/{key}</c>.</summary>
internal sealed class FakeRemoteServer : IAsyncDisposable
{
    public const string BaseUrl = "http://remote.test/flags";
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, int> _hits = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> _lastHeaders =
        new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, Func<HttpContext, Task>> _routes = new(StringComparer.Ordinal);

    private FakeRemoteServer(WebApplication app)
    {
        _app = app;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
    }

    public static async Task<FakeRemoteServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        var app = builder.Build();
        var server = new FakeRemoteServer(app);

        app.Run(context =>
        {
            var key = Uri.UnescapeDataString(context.Request.Path.Value!["/flags/".Length..]);
            server._hits.AddOrUpdate(key, 1, (_, count) => count + 1);
            server._lastHeaders[key] = context.Request.Headers.ToDictionary(
                h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);

            if (server._routes.TryGetValue(key, out var respond))
            {
                return respond(context);
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });

        await app.StartAsync();
        return server;
    }

    public HttpMessageHandler CreateHandler()
    {
        return _app.GetTestServer().CreateHandler();
    }

    public int Hits(string key)
    {
        return _hits.TryGetValue(key, out var count) ? count : 0;
    }

    /// <summary>A header of the last request for <paramref name="key" /> (several values are joined with a comma), or null.</summary>
    public string? LastHeader(string key, string header)
    {
        return _lastHeaders.TryGetValue(key, out var headers) && headers.TryGetValue(header, out var value)
            ? value
            : null;
    }

    public void Respond(string key, string json)
    {
        _routes[key] = context =>
        {
            context.Response.ContentType = "application/json";
            return context.Response.WriteAsync(json);
        };
    }

    public void Fail(string key, int statusCode)
    {
        _routes[key] = context =>
        {
            context.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        };
    }

    public void Hang(string key, TimeSpan delay, string json)
    {
        _routes[key] = async context =>
        {
            await Task.Delay(delay, context.RequestAborted);
            await context.Response.WriteAsync(json);
        };
    }

    public void Forget(string key)
    {
        _routes.TryRemove(key, out _);
    }
}
