using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Settings;

public class FeatureSettingsTests
{
    [Fact]
    public void Default_UsesEachDefault()
    {
        FeatureSettings.Default.Polling.ShouldBe(PollingSettings.Default);
        FeatureSettings.Default.HealthCheck.ShouldBe(HealthCheckSettings.Default);
        FeatureSettings.Default.Http.ShouldBe(HttpSettings.Default);
        FeatureSettings.Default.Database.ShouldBe(DatabaseSettings.Default);
    }

    [Fact]
    public void Apply_Null_ReturnsSameInstance()
    {
        FeatureSettings.Default.Apply(null).ShouldBeSameAs(FeatureSettings.Default);
    }

    [Fact]
    public void Apply_GlobalThenFeature_FeatureWinsPropertyByProperty()
    {
        var global = new SettingsOverride(
            new PollingOverride(true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5)),
            new HealthCheckOverride(true, null),
            new HttpOverride(new Uri("https://global.local")),
            new DatabaseOverride(null, "Global", "SELECT 1"));
        var feature = new SettingsOverride(
            new PollingOverride(null, TimeSpan.FromSeconds(5), null),
            null,
            new HttpOverride(new Uri("https://feature.local")),
            new DatabaseOverride("Data Source=feature.db", null, null));

        var effective = FeatureSettings.Default.Apply(global).Apply(feature);

        effective.Polling.Enabled.ShouldBeTrue(); // global
        effective.Polling.Interval.ShouldBe(TimeSpan.FromSeconds(5)); // feature (replaces, not cumulative)
        effective.Polling.Timeout.ShouldBe(TimeSpan.FromSeconds(5)); // global
        effective.HealthCheck.Enabled.ShouldBeTrue(); // global
        effective.HealthCheck.MaxStaleness.ShouldBe(TimeSpan.FromMinutes(5)); // library default
        effective.Http.BaseUrl.ShouldBe(new Uri("https://feature.local")); // feature
        effective.Database.ConnectionString
            .ShouldBe("Data Source=feature.db"); // feature (replaces the whole connection)
        effective.Database.ConnectionStringName.ShouldBeNull();
        effective.Database.Query.ShouldBe("SELECT 1"); // global
    }

    [Fact]
    public void Apply_FeatureCanDisableWhatGlobalEnables()
    {
        var global = new SettingsOverride(new PollingOverride(true, null, null), null, null);
        var feature = new SettingsOverride(new PollingOverride(false, null, null), null, null);

        FeatureSettings.Default.Apply(global).Apply(feature).Polling.Enabled.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_NullPart_Throws()
    {
        var polling = PollingSettings.Default;
        var healthCheck = HealthCheckSettings.Default;
        var http = HttpSettings.Default;
        var database = DatabaseSettings.Default;

        Should.Throw<ArgumentNullException>(() => new FeatureSettings(null!, healthCheck, http, database));
        Should.Throw<ArgumentNullException>(() => new FeatureSettings(polling, null!, http, database));
        Should.Throw<ArgumentNullException>(() => new FeatureSettings(polling, healthCheck, null!, database));
        Should.Throw<ArgumentNullException>(() => new FeatureSettings(polling, healthCheck, http, null!));
    }
}
