namespace Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;

/// <summary>
///     Stable <c>EventId</c>s of the library's log messages, documented in the README so that alerts can rely on them.
///     Never renumber an existing id.
/// </summary>
internal static class FeatureGateEventIds
{
    public const int RemoteRefreshSucceeded = 1001;
    public const int RemoteRefreshFailed = 1002;
    public const int LastKnownGoodKept = 1003;
    public const int CatalogReloadRejected = 1004;
    public const int FeatureExpired = 1005;
    public const int ChangedHandlerFailed = 1006;
}
