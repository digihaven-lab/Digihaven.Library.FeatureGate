namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Database properties set at one level (global or feature). Null means "not set here".</summary>
internal sealed class DatabaseOverride
{
    public DatabaseOverride(string? connectionString, string? connectionStringName, string? query)
    {
        ConnectionString = connectionString;
        ConnectionStringName = connectionStringName;
        Query = query;
    }

    public string? ConnectionString { get; }

    public string? ConnectionStringName { get; }

    public string? Query { get; }
}
