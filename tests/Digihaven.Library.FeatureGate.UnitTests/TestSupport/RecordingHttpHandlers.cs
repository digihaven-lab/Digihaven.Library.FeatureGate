using System.Net;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

/// <summary>Appends its label to the <c>X-Order</c> header, which shows the order of the pipeline.</summary>
internal abstract class LabelHandler(string label) : DelegatingHandler
{
    public const string Header = "X-Order";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.Headers.Add(Header, label);
        return base.SendAsync(request, cancellationToken);
    }
}

internal sealed class FirstHandler() : LabelHandler("first");

internal sealed class SecondHandler() : LabelHandler("second");

internal sealed class ConfiguredHandler() : LabelHandler("configured");

internal sealed class FactoryHandler(string label) : LabelHandler(label);

/// <summary>Primary handler: answers 200 and records the last request.</summary>
internal sealed class TerminalHandler : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    public IReadOnlyList<string> Order => LastRequest?.Headers.TryGetValues(LabelHandler.Header, out var values) == true
        ? [.. values]
        : [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        LastRequest = request;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("true") });
    }
}
