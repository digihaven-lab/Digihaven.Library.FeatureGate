namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>Effective <c>Database</c> settings of a feature (feature setting, else global setting, else default).</summary>
public sealed class RemoteDatabaseSettings
{
    /// <summary>Creates the settings.</summary>
    public RemoteDatabaseSettings(string? connectionString, string? connectionStringName, string query)
    {
        ConnectionString = connectionString;
        ConnectionStringName = connectionStringName;
        Query = query;
    }

    /// <summary>The inline <c>Database:ConnectionString</c>, if set.</summary>
    public string? ConnectionString { get; }

    /// <summary>The <c>Database:ConnectionStringName</c>, a key of the <c>ConnectionStrings</c> section, if set.</summary>
    public string? ConnectionStringName { get; }

    /// <summary>The <c>Database:Query</c>. <c>Remote:Key</c> is bound to its <c>Key</c> parameter.</summary>
    public string Query { get; }
}
