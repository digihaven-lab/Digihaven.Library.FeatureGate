namespace Digihaven.Library.FeatureGate.Application;

/// <summary>The last failed remote refresh of a feature: when, and why.</summary>
internal sealed record RefreshFailure(DateTimeOffset At, string Message);
