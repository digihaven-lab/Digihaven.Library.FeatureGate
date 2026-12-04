namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>HTTP properties set at one level (global or feature). Null means "not set here".</summary>
internal sealed class HttpOverride
{
    public HttpOverride(Uri? baseUrl, string? clientName = null)
    {
        BaseUrl = baseUrl;
        ClientName = clientName;
    }

    public Uri? BaseUrl { get; }

    public string? ClientName { get; }
}
