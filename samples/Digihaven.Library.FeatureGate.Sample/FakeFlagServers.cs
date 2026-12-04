using System.Collections.Concurrent;

namespace Digihaven.Library.FeatureGate.Sample;

/// <summary>
///     Four fake flag servers hosted in this app, each protected by the credential its HTTP client adds:
///     <list type="bullet">
///         <item><c>GET /remote/{key}</c>: default client of the feature gate, needs <c>X-Api-Key</c> (ApiKeyHandler).</item>
///         <item><c>GET /partner/flags/{key}</c>: named client "Partner", needs a bearer token (PartnerAuthHandler).</item>
///         <item><c>GET /payments/flags/{key}</c>: the application's own "Payments" client, needs <c>X-Payments-Key</c>.</item>
///         <item><c>GET /partner-api/v2/flags?name={key}</c>: the custom PartnerApi provider, returns an envelope.</item>
///     </list>
///     Values are changed with <c>PUT/DELETE /servers/{server}/flags/{key}</c>; <c>GET /servers/{server}/last-request</c>
///     shows
///     the headers of the last call, including <c>X-Pipeline</c>, the order of the handlers.
/// </summary>
internal static class FakeFlagServers
{
    private static readonly ConcurrentDictionary<string, Server> Servers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["remote"] = new Server(new ConcurrentDictionary<string, string> { ["layout"] = "\"compact\"" }),
        ["partner"] = new Server(new ConcurrentDictionary<string, string> { ["delivery"] = "\"express\"" }),
        ["payments"] = new Server(new ConcurrentDictionary<string, string> { ["payment-mode"] = "\"instant\"" }),
        ["partner-api"] = new Server(new ConcurrentDictionary<string, string> { ["recommendations"] = "\"ml-v2\"" })
    };

    public static void MapFakeFlagServers(this WebApplication app)
    {
        var configuration = app.Configuration;

        app.MapGet("/remote/{key}", (string key, HttpRequest request) =>
            Serve("remote", key, request, request.Headers["X-Api-Key"] == configuration["Sample:ApiKey"]));

        app.MapGet("/partner/flags/{key}", (string key, HttpRequest request) =>
            Serve("partner", key, request,
                request.Headers.Authorization == $"Bearer {configuration["Sample:PartnerToken"]}"));

        app.MapGet("/payments/flags/{key}", (string key, HttpRequest request) =>
            Serve("payments", key, request, request.Headers["X-Payments-Key"] == configuration["Sample:PaymentsKey"]));

        app.MapGet("/partner-api/v2/flags", (string name, HttpRequest request) =>
        {
            Servers["partner-api"].Record(request);
            if (request.Headers.Authorization != $"Bearer {configuration["Sample:PartnerToken"]}")
            {
                return Results.Unauthorized();
            }

            return Servers["partner-api"].Flags.TryGetValue(name, out var json)
                ? Results.Ok(new { name, json }) // envelope: the custom provider unwraps "json"
                : Results.NotFound();
        });

        app.MapPut("/servers/{server}/flags/{key}", async (string server, string key, HttpRequest request) =>
        {
            if (!Servers.TryGetValue(server, out var target))
            {
                return Results.NotFound();
            }

            using var reader = new StreamReader(request.Body);
            target.Flags[key] = await reader.ReadToEndAsync();
            return Results.NoContent();
        });

        app.MapDelete("/servers/{server}/flags/{key}", (string server, string key) =>
            Servers.TryGetValue(server, out var target) && target.Flags.TryRemove(key, out _)
                ? Results.NoContent()
                : Results.NotFound());

        app.MapGet("/servers/{server}/last-request", (string server) =>
            Servers.TryGetValue(server, out var target) ? Results.Ok(target.LastHeaders) : Results.NotFound());
    }

    private static IResult Serve(string server, string key, HttpRequest request, bool authorized)
    {
        var target = Servers[server];
        target.Record(request);

        if (!authorized)
        {
            return Results.Unauthorized(); // the feature gate logs a warning and the appsettings value applies
        }

        return target.Flags.TryGetValue(key, out var json)
            ? Results.Text(json, "application/json")
            : Results.NotFound();
    }

    private sealed class Server(ConcurrentDictionary<string, string> flags)
    {
        public ConcurrentDictionary<string, string> Flags { get; } = flags;

        public IReadOnlyDictionary<string, string> LastHeaders { get; private set; } = new Dictionary<string, string>();

        public void Record(HttpRequest request)
        {
            LastHeaders = request.Headers
                .Where(h => h.Key.StartsWith("X-", StringComparison.OrdinalIgnoreCase) ||
                            h.Key is "Authorization" or "User-Agent")
                .ToDictionary(h => h.Key, h => h.Value.ToString());
        }
    }
}
