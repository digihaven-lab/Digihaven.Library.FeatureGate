using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Settings;

public class DatabaseSettingsTests
{
    [Fact]
    public void Default_HasNoConnectionAndTheDefaultQuery()
    {
        DatabaseSettings.Default.ConnectionString.ShouldBeNull();
        DatabaseSettings.Default.ConnectionStringName.ShouldBeNull();
        DatabaseSettings.Default.HasConnection.ShouldBeFalse();
        DatabaseSettings.Default.Query.ShouldBe("SELECT Value FROM FeatureGateValues WHERE FeatureKey = @Key");
    }

    [Fact]
    public void Constructor_ConnectionString_HasConnection()
    {
        var settings = new DatabaseSettings("Data Source=a.db", null, "SELECT 1");

        settings.HasConnection.ShouldBeTrue();
        settings.ConnectionString.ShouldBe("Data Source=a.db");
        settings.Query.ShouldBe("SELECT 1");
    }

    [Fact]
    public void Constructor_ConnectionStringName_HasConnection()
    {
        new DatabaseSettings(null, "FeatureGate", "SELECT 1").HasConnection.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_BothConnectionFields_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new DatabaseSettings("Data Source=a.db", "FeatureGate", "SELECT 1"))
            .Message.ShouldContain("cannot both be set");
    }

    [Theory]
    [InlineData("", null, "SELECT 1", "Database:ConnectionString")]
    [InlineData(null, " ", "SELECT 1", "Database:ConnectionStringName")]
    [InlineData(null, null, " ", "Database:Query")]
    [InlineData(null, null, null, "Database:Query")]
    public void Constructor_EmptyValue_Throws(string? connectionString, string? connectionStringName, string? query,
        string path)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new DatabaseSettings(connectionString, connectionStringName, query))
            .Message.ShouldContain(path);
    }

    [Fact]
    public void Apply_NullOrUnsetOverride_ReturnsSameInstance()
    {
        var settings = new DatabaseSettings(null, "FeatureGate", "SELECT 1");

        settings.Apply(null).ShouldBeSameAs(settings);
        settings.Apply(new DatabaseOverride(null, null, null)).ShouldBeSameAs(settings);
    }

    [Fact]
    public void Apply_ConnectionString_ReplacesTheWholeConnection()
    {
        var effective =
            new DatabaseSettings(null, "Global", "SELECT 1").Apply(new DatabaseOverride("Data Source=f.db", null,
                null));

        effective.ConnectionString.ShouldBe("Data Source=f.db");
        effective.ConnectionStringName.ShouldBeNull();
        effective.Query.ShouldBe("SELECT 1");
    }

    [Fact]
    public void Apply_ConnectionStringName_ReplacesTheWholeConnection()
    {
        var effective =
            new DatabaseSettings("Data Source=g.db", null, "SELECT 1").Apply(
                new DatabaseOverride(null, "Feature", null));

        effective.ConnectionString.ShouldBeNull();
        effective.ConnectionStringName.ShouldBe("Feature");
    }

    [Fact]
    public void Apply_QueryOnly_KeepsTheConnection()
    {
        var effective =
            new DatabaseSettings(null, "Global", "SELECT 1").Apply(new DatabaseOverride(null, null, "SELECT 2"));

        effective.ConnectionStringName.ShouldBe("Global");
        effective.Query.ShouldBe("SELECT 2");
    }

    [Fact]
    public void Apply_BothConnectionFieldsAtTheSameLevel_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
            DatabaseSettings.Default.Apply(new DatabaseOverride("Data Source=a.db", "FeatureGate", null)));
    }
}
