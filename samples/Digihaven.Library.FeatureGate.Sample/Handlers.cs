using System.Net.Http.Headers;

namespace Digihaven.Library.FeatureGate.Sample;

/// <summary>Records each handler of a pipeline in the <c>X-Pipeline</c> header, so the fake servers can show the order.</summary>
internal static class Pipeline
{
    public const string Header = "X-Pipeline";

    public static void Mark(HttpRequestMessage request, string step)
    {
        request.Headers.Add(Header, step);
    }
}

/// <summary>Default client: adds the API key expected by the default flag server (<c>/remote</c>).</summary>
internal sealed class ApiKeyHandler(IConfiguration configuration) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.Headers.Add("X-Api-Key", configuration["Sample:ApiKey"]);
        Pipeline.Mark(request, "api-key");
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>
///     Partner clients: adds the bearer token expected by the partner servers (<c>/partner</c> and
///     <c>/partner-api</c>).
/// </summary>
internal sealed class PartnerAuthHandler(IConfiguration configuration) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", configuration["Sample:PartnerToken"]);
        Pipeline.Mark(request, "partner-auth");
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>
///     Logs every call and its duration. Resolved from dependency injection, like any handler added with
///     <c>Add&lt;T&gt;()</c>.
/// </summary>
internal sealed partial class TracingHandler(ILogger<TracingHandler> logger, TimeProvider time) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Pipeline.Mark(request, "tracing");
        var started = time.GetTimestamp();
        var response = await base.SendAsync(request, cancellationToken);
        LogCall(logger, request.Method, request.RequestUri, (int)response.StatusCode,
            time.GetElapsedTime(started).TotalMilliseconds);
        return response;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Feature gate call {Method} {Uri}: {StatusCode} in {ElapsedMs:0.0} ms")]
    private static partial void LogCall(ILogger logger, HttpMethod method, Uri? uri, int statusCode, double elapsedMs);
}

/// <summary>A handler added through the <c>configure</c> callback: it runs inside the handlers of the list.</summary>
internal sealed class ConfiguredHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Pipeline.Mark(request, "configure");
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>Handler of the application's own <c>Payments</c> client, reused as is by the feature gate.</summary>
internal sealed class PaymentsKeyHandler(IConfiguration configuration) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.Headers.Add("X-Payments-Key", configuration["Sample:PaymentsKey"]);
        Pipeline.Mark(request, "payments-key");
        return base.SendAsync(request, cancellationToken);
    }
}
