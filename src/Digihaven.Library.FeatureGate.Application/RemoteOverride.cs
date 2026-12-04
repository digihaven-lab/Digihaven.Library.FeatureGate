using Digihaven.Library.FeatureGate.Domain.Behaviours;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>
///     A remote value applied on top of the appsettings value: when it was received, and whether it is only kept as the
///     last known good value because the latest refresh failed.
/// </summary>
internal sealed record RemoteOverride(IFeatureBehaviour Behaviour, DateTimeOffset FetchedAt, bool IsLastKnownGood);
