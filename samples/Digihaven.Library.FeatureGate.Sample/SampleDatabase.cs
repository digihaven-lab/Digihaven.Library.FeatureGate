using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Digihaven.Library.FeatureGate.Sample;

/// <summary>
///     The SQLite tables read by the built-in Database source:
///     <list type="bullet">
///         <item><c>featuregate.db</c>, table <c>FeatureGateValues</c> (default query): feature "Search".</item>
///         <item>
///             <c>featuregate.db</c>, table <c>ShippingFlags</c> (custom <c>Database:Query</c> on the feature): feature
///             "Shipping".
///         </item>
///         <item>
///             <c>warehouse.db</c>, table <c>FeatureGateValues</c> (inline <c>Database:ConnectionString</c> on the
///             feature): feature "Warehouse".
///         </item>
///     </list>
/// </summary>
internal sealed class SampleDatabase(string featureGateConnectionString, string warehouseConnectionString)
{
    private const string Upsert =
        "INSERT INTO {0} ({1}, {2}) VALUES ($key, $value) ON CONFLICT ({1}) DO UPDATE SET {2} = excluded.{2}";

    public void Seed()
    {
        Execute(featureGateConnectionString,
            "CREATE TABLE IF NOT EXISTS FeatureGateValues (FeatureKey TEXT PRIMARY KEY, Value TEXT)");
        Execute(featureGateConnectionString,
            "CREATE TABLE IF NOT EXISTS ShippingFlags (Name TEXT PRIMARY KEY, Json TEXT)");
        Execute(warehouseConnectionString,
            "CREATE TABLE IF NOT EXISTS FeatureGateValues (FeatureKey TEXT PRIMARY KEY, Value TEXT)");

        Set("main", "search-version", "2");
        Set("shipping", "shipping", "[20, 80]");
        Set("warehouse", "warehouse", "\"lyon\"");
    }

    /// <summary>Sets a value; <paramref name="table" /> is "main", "shipping" or "warehouse".</summary>
    public bool Set(string table, string key, string json)
    {
        if (Target(table) is not { } target)
        {
            return false;
        }

        var sql = string.Format(CultureInfo.InvariantCulture, Upsert, target.Table, target.KeyColumn,
            target.ValueColumn);
        Execute(target.ConnectionString, sql, ("$key", key), ("$value", json));
        return true;
    }

    public bool Delete(string table, string key)
    {
        if (Target(table) is not { } target)
        {
            return false;
        }

        Execute(target.ConnectionString, $"DELETE FROM {target.Table} WHERE {target.KeyColumn} = $key", ("$key", key));
        return true;
    }

    private (string ConnectionString, string Table, string KeyColumn, string ValueColumn)? Target(string table)
    {
        return table.ToUpperInvariant() switch
        {
            "MAIN" => (featureGateConnectionString, "FeatureGateValues", "FeatureKey", "Value"),
            "SHIPPING" => (featureGateConnectionString, "ShippingFlags", "Name", "Json"),
            "WAREHOUSE" => (warehouseConnectionString, "FeatureGateValues", "FeatureKey", "Value"),
            _ => null
        };
    }

    private static void Execute(string connectionString, string sql, params (string Name, string Value)[] parameters)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }
}
