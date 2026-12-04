using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application.Ports.Driving;

/// <summary>
///     Why a feature returns what it returns right now: its declaration, where its value comes from and how its remote
///     refreshes are going. Returned by <see cref="IFeatureGate.GetDetails" />; meant for diagnostics endpoints and logs.
/// </summary>
public sealed class FeatureDetails
{
    /// <summary>Creates the details (the library builds them; public so that test doubles can too).</summary>
    public FeatureDetails(
        string name,
        FeatureType type,
        FeatureValueSource valueSource,
        string? description = null,
        string? owner = null,
        DateTimeOffset? expiresOn = null,
        string? remoteSource = null,
        string? remoteKey = null,
        DateTimeOffset? remoteValueReceivedAt = null,
        DateTimeOffset? lastSuccessfulRefresh = null,
        DateTimeOffset? lastFailedRefresh = null,
        string? lastRefreshError = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        Type = type;
        ValueSource = valueSource;
        Description = description;
        Owner = owner;
        ExpiresOn = expiresOn;
        RemoteSource = remoteSource;
        RemoteKey = remoteKey;
        RemoteValueReceivedAt = remoteValueReceivedAt;
        LastSuccessfulRefresh = lastSuccessfulRefresh;
        LastFailedRefresh = lastFailedRefresh;
        LastRefreshError = lastRefreshError;
    }

    /// <summary>The feature name, as declared in appsettings.</summary>
    public string Name { get; }

    /// <summary>The declared type.</summary>
    public FeatureType Type { get; }

    /// <summary>Where the value returned right now comes from.</summary>
    public FeatureValueSource ValueSource { get; }

    /// <summary>The <c>Description</c>, or null.</summary>
    public string? Description { get; }

    /// <summary>The <c>Owner</c>, or null.</summary>
    public string? Owner { get; }

    /// <summary>The <c>ExpiresOn</c> date, or null if the feature never expires.</summary>
    public DateTimeOffset? ExpiresOn { get; }

    /// <summary>True when the feature is past its <c>ExpiresOn</c> date and returns its <c>ExpiredValue</c>.</summary>
    public bool IsExpired => ValueSource == FeatureValueSource.Expired;

    /// <summary>The <c>Remote:Source</c>, or null when the feature isn't remote.</summary>
    public string? RemoteSource { get; }

    /// <summary>The <c>Remote:Key</c>, or null when the feature isn't remote.</summary>
    public string? RemoteKey { get; }

    /// <summary>When the remote value currently applied was received, or null when no remote value applies.</summary>
    public DateTimeOffset? RemoteValueReceivedAt { get; }

    /// <summary>The last successful remote refresh (including "no value"), or null.</summary>
    public DateTimeOffset? LastSuccessfulRefresh { get; }

    /// <summary>The last failed remote refresh since the last success, or null.</summary>
    public DateTimeOffset? LastFailedRefresh { get; }

    /// <summary>The error message of <see cref="LastFailedRefresh" />, or null.</summary>
    public string? LastRefreshError { get; }
}
