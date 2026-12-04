using System.Data.Common;
using Digihaven.Library.FeatureGate.Adapters.Driven.Database;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Data.Sqlite;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Database;

/// <summary>Runs against a real in-memory SQLite database, kept alive by <see cref="_keepAlive" />.</summary>
public sealed class DatabaseFeatureValueProviderTests : IDisposable
{
    private readonly string _connectionString = $"Data Source=fg-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _keepAlive;

    public DatabaseFeatureValueProviderTests()
    {
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();
        Execute("""
                CREATE TABLE FeatureGateValues (FeatureKey TEXT PRIMARY KEY, Value);
                INSERT INTO FeatureGateValues VALUES ('json', '"dark"');
                INSERT INTO FeatureGateValues VALUES ('null', NULL);
                INSERT INTO FeatureGateValues VALUES ('integer', 2);
                INSERT INTO FeatureGateValues VALUES ('real', 25.5);
                """);
    }

    public void Dispose()
    {
        _keepAlive.Dispose();
    }

    private void Execute(string sql)
    {
        using var command = _keepAlive.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private DatabaseFeatureValueProvider Create(params (string Key, string? Value)[] configuration)
    {
        return new DatabaseFeatureValueProvider(SqliteFactory.Instance, InMemoryConfiguration.Build(configuration));
    }

    private RemoteValueRequest Request(string key, string? connectionString = null, string? connectionStringName = null,
        string? query = null)
    {
        return new RemoteValueRequest("Feature", key, FeatureType.StringSelector, null,
            new RemoteDatabaseSettings(
                connectionStringName is null ? connectionString ?? _connectionString : null,
                connectionStringName,
                query ?? DatabaseSettings.DefaultQuery));
    }

    [Fact]
    public void Name_IsDatabase()
    {
        Create().Name.ShouldBe("Database");
    }

    [Fact]
    public async Task FetchAsync_TextValue_IsReturnedAsIs()
    {
        (await Create().FetchAsync(Request("json"), CancellationToken.None)).ShouldBe("\"dark\"");
    }

    [Theory]
    [InlineData("null")]
    [InlineData("missing")]
    public async Task FetchAsync_NullOrNoRow_ReturnsNull(string key)
    {
        (await Create().FetchAsync(Request(key), CancellationToken.None)).ShouldBeNull();
    }

    [Theory]
    [InlineData("integer", "2")]
    [InlineData("real", "25.5")]
    public async Task FetchAsync_NonTextScalar_IsSerializedToJson(string key, string expected)
    {
        (await Create().FetchAsync(Request(key), CancellationToken.None)).ShouldBe(expected);
    }

    [Fact]
    public async Task FetchAsync_KeyIsBoundAsParameter_NotConcatenated()
    {
        var value = await Create().FetchAsync(Request("json' OR '1'='1"), CancellationToken.None);

        value.ShouldBeNull();
    }

    [Fact]
    public async Task FetchAsync_CustomQuery_IsUsed()
    {
        var value = await Create().FetchAsync(
            Request("JSON", query: "SELECT Value FROM FeatureGateValues WHERE FeatureKey = lower(@Key)"),
            CancellationToken.None);

        value.ShouldBe("\"dark\"");
    }

    [Fact]
    public async Task FetchAsync_ConnectionStringName_IsResolvedFromConnectionStrings()
    {
        var provider = Create(("ConnectionStrings:FeatureGate", _connectionString));

        (await provider.FetchAsync(Request("json", connectionStringName: "FeatureGate"), CancellationToken.None))
            .ShouldBe("\"dark\"");
    }

    [Fact]
    public async Task FetchAsync_UnknownConnectionStringName_Throws()
    {
        var exception = await Should.ThrowAsync<FeatureGateException>(() =>
            Create().FetchAsync(Request("json", connectionStringName: "FeatureGate"), CancellationToken.None));

        exception.Message.ShouldContain("'FeatureGate' is not found in 'ConnectionStrings'");
    }

    [Fact]
    public async Task FetchAsync_NoConnection_Throws()
    {
        var request = new RemoteValueRequest("Feature", "json", FeatureType.StringSelector, null,
            new RemoteDatabaseSettings(null, null, DatabaseSettings.DefaultQuery));

        var exception =
            await Should.ThrowAsync<FeatureGateException>(() => Create().FetchAsync(request, CancellationToken.None));

        exception.Message.ShouldContain("has no 'Database:ConnectionString' nor 'Database:ConnectionStringName'");
    }

    [Fact]
    public async Task FetchAsync_NoDatabaseSettings_Throws()
    {
        var request = new RemoteValueRequest("Feature", "json", FeatureType.StringSelector, null);

        var exception =
            await Should.ThrowAsync<FeatureGateException>(() => Create().FetchAsync(request, CancellationToken.None));

        exception.Message.ShouldContain("has no 'Database' settings");
    }

    [Fact]
    public async Task FetchAsync_FactoryCreatesNoConnection_Throws()
    {
        var factory = Substitute.For<DbProviderFactory>();
        factory.CreateConnection().Returns((DbConnection?)null);
        var provider = new DatabaseFeatureValueProvider(factory, InMemoryConfiguration.Build());

        await Should.ThrowAsync<FeatureGateException>(() =>
            provider.FetchAsync(Request("json"), CancellationToken.None));
    }

    [Fact]
    public async Task FetchAsync_InvalidQuery_Throws()
    {
        await Should.ThrowAsync<SqliteException>(() =>
            Create().FetchAsync(Request("json", query: "SELECT Value FROM Missing WHERE FeatureKey = @Key"),
                CancellationToken.None));
    }

    [Fact]
    public async Task FetchAsync_Cancelled_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() =>
            Create().FetchAsync(Request("json"), cancellation.Token));
    }

    [Fact]
    public async Task FetchAsync_NullRequest_Throws()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => Create().FetchAsync(null!, CancellationToken.None));
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() =>
            new DatabaseFeatureValueProvider(null!, InMemoryConfiguration.Build()));
        Should.Throw<ArgumentNullException>(() => new DatabaseFeatureValueProvider(SqliteFactory.Instance, null!));
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(42L, "42")]
    public void ToPayload_Scalar_IsJson(object value, string expected)
    {
        DatabaseFeatureValueProvider.ToPayload(value).ShouldBe(expected);
    }

    [Fact]
    public void ToPayload_DbNull_IsNull()
    {
        DatabaseFeatureValueProvider.ToPayload(DBNull.Value).ShouldBeNull();
    }
}
