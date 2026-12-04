using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>What a remote provider is asked for.</summary>
public sealed class RemoteValueRequest
{
    /// <summary>Creates a request.</summary>
    public RemoteValueRequest(
        string featureName,
        string key,
        FeatureType type,
        Uri? httpBaseUrl,
        RemoteDatabaseSettings? database = null,
        string? httpClientName = null)
    {
        FeatureName = featureName;
        Key = key;
        Type = type;
        HttpBaseUrl = httpBaseUrl;
        Database = database;
        HttpClientName = httpClientName;
    }

    /// <summary>Name of the feature in appsettings.</summary>
    public string FeatureName { get; }

    /// <summary>The <c>Remote:Key</c> of the feature.</summary>
    public string Key { get; }

    /// <summary>The type declared in appsettings. The returned value must match it.</summary>
    public FeatureType Type { get; }

    /// <summary>The effective <c>Http:BaseUrl</c> (feature setting, else global setting), if any.</summary>
    public Uri? HttpBaseUrl { get; }

    /// <summary>The effective <c>Database</c> settings (feature setting, else global setting, else default).</summary>
    public RemoteDatabaseSettings? Database { get; }

    /// <summary>The effective <c>Http:Client</c> (feature setting, else global setting); null means the default client.</summary>
    public string? HttpClientName { get; }
}
