using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Effective HTTP settings of a remote feature.</summary>
internal sealed record HttpSettings
{
    public HttpSettings(Uri? baseUrl, string? clientName = null)
    {
        if (baseUrl is not null && (!baseUrl.IsAbsoluteUri ||
                                    (baseUrl.Scheme != Uri.UriSchemeHttp && baseUrl.Scheme != Uri.UriSchemeHttps)))
        {
            throw new InvalidFeatureDefinitionException(
                $"'Http:BaseUrl' must be an absolute http or https URL, got '{baseUrl}'.");
        }

        if (clientName is not null && string.IsNullOrWhiteSpace(clientName))
        {
            throw new InvalidFeatureDefinitionException("'Http:Client' must not be empty.");
        }

        BaseUrl = baseUrl;
        ClientName = clientName?.Trim();
    }

    public static HttpSettings Default { get; } = new((Uri?)null);

    public Uri? BaseUrl { get; }

    /// <summary>The HTTP client declared in code (<c>AddHttpClient(name, ...)</c>); null means the default client.</summary>
    public string? ClientName { get; }

    /// <summary>Each property set in the override replaces the current one; unset properties are kept.</summary>
    public HttpSettings Apply(HttpOverride? overrides)
    {
        return overrides is null || (overrides.BaseUrl is null && overrides.ClientName is null)
            ? this
            : new HttpSettings(overrides.BaseUrl ?? BaseUrl, overrides.ClientName ?? ClientName);
    }
}
