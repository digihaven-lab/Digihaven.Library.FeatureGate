using Microsoft.Data.Sqlite;

namespace Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;

/// <summary>A real SQLite database file holding the <c>FeatureGateValues</c> table read by the built-in Database provider.</summary>
internal sealed class SqliteFeatureStore : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"featuregate-{Guid.NewGuid():N}.db");

    private SqliteFeatureStore()
    {
        ConnectionString = new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false }.ToString();
    }

    public string ConnectionString { get; }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_path);
        }
        catch (IOException)
        {
            // Best effort: the file lives in the temp folder.
        }
    }

    public static SqliteFeatureStore Create()
    {
        var store = new SqliteFeatureStore();
        store.Execute("CREATE TABLE FeatureGateValues (FeatureKey TEXT PRIMARY KEY, Value TEXT)");
        return store;
    }

    public void Set(string key, string? json)
    {
        Execute(
            "INSERT INTO FeatureGateValues (FeatureKey, Value) VALUES ($key, $value) "
            + "ON CONFLICT (FeatureKey) DO UPDATE SET Value = excluded.Value",
            ("$key", key),
            ("$value", json));
    }

    public void Delete(string key)
    {
        Execute("DELETE FROM FeatureGateValues WHERE FeatureKey = $key", ("$key", key));
    }

    public void Drop()
    {
        Execute("DROP TABLE FeatureGateValues");
    }

    private void Execute(string sql, params (string Name, string? Value)[] parameters)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, (object?)value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }
}
