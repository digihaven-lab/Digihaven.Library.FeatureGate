namespace Digihaven.Library.FeatureGate.Domain.Remote;

/// <summary>
///     Names of the remote sources shipped with the library (<c>Remote:Source</c>). They live in the domain so that the
///     configuration rules (an Http feature needs <c>Http:BaseUrl</c>, a Database feature needs a connection) don't depend
///     on
///     the adapters that implement those sources.
/// </summary>
internal static class BuiltInSources
{
    public const string Http = "Http";
    public const string Database = "Database";
}
