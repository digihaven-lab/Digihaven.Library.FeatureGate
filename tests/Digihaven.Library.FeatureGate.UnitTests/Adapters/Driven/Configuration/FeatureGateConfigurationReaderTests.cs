using Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Configuration;

public class FeatureGateConfigurationReaderTests
{
    private static readonly string[] KnownSources = ["Http", "Database"];

    private static Feature Get(FeatureCatalog catalog, string name)
    {
        catalog.TryGet(new FeatureName(name), out var feature).ShouldBeTrue();
        return feature!;
    }

    [Fact]
    public void Read_EveryFeatureType_BuildsCatalog()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:NewCheckout:Type", "Boolean"),
            ("Features:NewCheckout:Value", "true"),
            ("Features:NewCheckout:Description", "New checkout flow"),
            ("Features:BetaUi:Type", "Percentage"),
            ("Features:BetaUi:Value", "25"),
            ("Features:Pricing:Type", "Ranged"),
            ("Features:Pricing:Value:0", "10"),
            ("Features:Pricing:Value:1", "60"),
            ("Features:Pricing:Value:2", "30"),
            ("Features:ApiVersion:Type", "Selector"),
            ("Features:ApiVersion:Value", "2"),
            ("Features:Theme:Type", "StringSelector"),
            ("Features:Theme:Value", "dark"),
            ("Features:Campaign:Type", "ScheduledSelector"),
            ("Features:Campaign:Default", "0"),
            ("Features:Campaign:Schedule:0:From", "2026-12-01T00:00:00Z"),
            ("Features:Campaign:Schedule:0:To", "2026-12-24T00:00:00Z"),
            ("Features:Campaign:Schedule:0:Value", "1"),
            ("Features:Campaign:Schedule:1:From", "2026-12-24T00:00:00Z"),
            ("Features:Campaign:Schedule:1:Value", "2"),
            ("Features:Banner:Type", "ScheduledStringSelector"),
            ("Features:Banner:Default", "none"));

        var catalog = FeatureGateConfigurationReader.Read(section, KnownSources);

        catalog.Features.Count.ShouldBe(7);
        Get(catalog, "NewCheckout").Behaviour.ShouldBe(new BooleanBehaviour(true));
        Get(catalog, "NewCheckout").Description.ShouldBe("New checkout flow");
        Get(catalog, "BetaUi").Behaviour.ShouldBe(new PercentageBehaviour(25));
        Get(catalog, "Pricing").Behaviour.ShouldBeOfType<RangedBehaviour>().Weights.ShouldBe([10m, 60m, 30m]);
        Get(catalog, "ApiVersion").Behaviour.ShouldBe(new SelectorBehaviour(2));
        Get(catalog, "Theme").Behaviour.ShouldBe(new StringSelectorBehaviour("dark"));
        Get(catalog, "Campaign").Behaviour.ShouldBeOfType<ScheduledSelectorBehaviour>().Schedule.Windows.Count
            .ShouldBe(2);
        Get(catalog, "Banner").Behaviour.ShouldBeOfType<ScheduledStringSelectorBehaviour>().Schedule.Default
            .ShouldBe("none");
        Get(catalog, "Theme").IsRemote.ShouldBeFalse();
    }

    [Fact]
    public void Read_NoFeaturesSection_ReturnsEmptyCatalog()
    {
        FeatureGateConfigurationReader.Read(InMemoryConfiguration.Section(), KnownSources).Features.ShouldBeEmpty();
    }

    [Fact]
    public void Read_SettingsResolution_FeatureThenGlobalThenDefaults()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Polling:Enabled", "true"),
            ("Settings:Polling:Interval", "00:00:30"),
            ("Settings:Polling:Timeout", "00:00:05"),
            ("Settings:HealthCheck:Enabled", "true"),
            ("Settings:Http:BaseUrl", "https://global.local/features"),
            ("Features:Search:Type", "Selector"),
            ("Features:Search:Value", "1"),
            ("Features:Search:Remote:Source", "Http"),
            ("Features:Search:Remote:Key", "search-version"),
            ("Features:Search:Settings:Polling:Interval", "00:00:05"),
            ("Features:Search:Settings:HealthCheck:Enabled", "false"),
            ("Features:Search:Settings:HealthCheck:MaxStaleness", "00:01:00"),
            ("Features:Search:Settings:Http:BaseUrl", "https://feature.local/flags"),
            ("Features:Other:Type", "Selector"),
            ("Features:Other:Value", "1"),
            ("Features:Other:Remote:Source", "http"),
            ("Features:Other:Remote:Key", "other"));

        var catalog = FeatureGateConfigurationReader.Read(section, KnownSources);

        var search = Get(catalog, "Search");
        search.Remote!.Source.ShouldBe("Http");
        search.Remote.Key.ShouldBe("search-version");
        search.Settings.Polling.Enabled.ShouldBeTrue();
        search.Settings.Polling.Interval.ShouldBe(TimeSpan.FromSeconds(5));
        search.Settings.Polling.Timeout.ShouldBe(TimeSpan.FromSeconds(5));
        search.Settings.HealthCheck.Enabled.ShouldBeFalse();
        search.Settings.HealthCheck.MaxStaleness.ShouldBe(TimeSpan.FromMinutes(1));
        search.Settings.Http.BaseUrl.ShouldBe(new Uri("https://feature.local/flags"));

        var other = Get(catalog, "Other");
        other.Settings.Polling.Interval.ShouldBe(TimeSpan.FromSeconds(30));
        other.Settings.HealthCheck.Enabled.ShouldBeTrue();
        other.Settings.HealthCheck.MaxStaleness.ShouldBe(TimeSpan.FromMinutes(5));
        other.Settings.Http.BaseUrl.ShouldBe(new Uri("https://global.local/features"));
    }

    [Fact]
    public void Read_SeveralInvalidFeatures_ReportsEveryError()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Ranged"),
            ("Features:A:Value:0", "10"),
            ("Features:A:Value:1", "20"),
            ("Features:B:Type", "Unknown"),
            ("Features:C:Type", "Selector"),
            ("Features:C:Value", "1"));

        var exception =
            Should.Throw<InvalidFeatureDefinitionException>(() =>
                FeatureGateConfigurationReader.Read(section, KnownSources));

        exception.Errors.Count.ShouldBe(2);
        exception.Errors[0].ShouldStartWith("Feature 'A': ");
        exception.Errors[0].ShouldContain("must sum to 100");
        exception.Errors[1].ShouldStartWith("Feature 'B': ");
    }

    [Fact]
    public void Read_UnknownRemoteSource_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Redis"),
            ("Features:A:Remote:Key", "a"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain("'Remote:Source' 'Redis' has no registered provider. Registered: Http, Database.");
    }

    [Fact]
    public void Read_UnknownRemoteSourceWithoutKnownList_IsAccepted()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Redis"),
            ("Features:A:Remote:Key", "a"));

        Get(FeatureGateConfigurationReader.Read(section, null), "A").Remote!.Source.ShouldBe("Redis");
    }

    [Fact]
    public void Read_HttpSourceWithoutBaseUrl_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain("'Http:BaseUrl' is required");
    }

    [Fact]
    public void Read_RemoteWithoutKey_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Database"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain("'Remote:Key' is required");
    }

    [Theory]
    [InlineData("Polling:Enabled", "maybe", "'Polling:Enabled' must be true or false")]
    [InlineData("Polling:Interval", "soon", "'Polling:Interval' must be a duration")]
    [InlineData("Polling:Timeout", "-00:00:01", "'Polling:Timeout' must be greater than zero")]
    [InlineData("HealthCheck:Enabled", "1", "'HealthCheck:Enabled' must be true or false")]
    [InlineData("HealthCheck:MaxStaleness", "x", "'HealthCheck:MaxStaleness' must be a duration")]
    [InlineData("Http:BaseUrl", "not a url", "'Http:BaseUrl' must be an absolute URL")]
    [InlineData("Http:BaseUrl", "ftp://config.local", "must be an absolute http or https URL")]
    public void Read_InvalidGlobalSetting_ReportsSettingsError(string key, string value, string expected)
    {
        var section = InMemoryConfiguration.Section(("Settings:" + key, value));

        var exception =
            Should.Throw<InvalidFeatureDefinitionException>(() =>
                FeatureGateConfigurationReader.Read(section, KnownSources));

        exception.Errors.ShouldHaveSingleItem().ShouldStartWith("FeatureGate:Settings: ");
        exception.Message.ShouldContain(expected);
    }

    [Fact]
    public void Read_InvalidFeatureSetting_ReportsFeatureError()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Settings:Polling:Interval", "00:00:00"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Errors.ShouldHaveSingleItem()
            .ShouldBe("Feature 'A': 'Polling:Interval' must be greater than zero, got 00:00:00.");
    }

    [Fact]
    public void Read_ScheduledWithNonUtcDate_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "ScheduledSelector"),
            ("Features:A:Default", "0"),
            ("Features:A:Schedule:0:From", "2026-12-01"),
            ("Features:A:Schedule:0:Value", "1"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain("is not a UTC date");
    }

    [Fact]
    public void Read_Null_Throws()
    {
        Should.Throw<ArgumentNullException>(() => FeatureGateConfigurationReader.Read(null!, KnownSources));
    }

    [Fact]
    public void Read_DatabaseSettings_FeatureConnectionReplacesGlobalConnection()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Database:ConnectionStringName", "Global"),
            ("Settings:Database:Query", "SELECT V FROM T WHERE K = @Key"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Database"),
            ("Features:A:Remote:Key", "a"),
            ("Features:A:Settings:Database:ConnectionString", "Data Source=a.db"),
            ("Features:B:Type", "Boolean"),
            ("Features:B:Value", "true"),
            ("Features:B:Remote:Source", "database"),
            ("Features:B:Remote:Key", "b"));

        var catalog = FeatureGateConfigurationReader.Read(section, KnownSources);

        var a = Get(catalog, "A").Settings.Database;
        a.ConnectionString.ShouldBe("Data Source=a.db");
        a.ConnectionStringName.ShouldBeNull();
        a.Query.ShouldBe("SELECT V FROM T WHERE K = @Key");
        Get(catalog, "B").Settings.Database.ConnectionStringName.ShouldBe("Global");
    }

    [Fact]
    public void Read_DatabaseSourceWithoutConnection_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Database"),
            ("Features:A:Remote:Key", "a"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain("'Database:ConnectionString' or 'Database:ConnectionStringName' is required");
    }

    [Fact]
    public void Read_DatabaseConnectionStringNameMissingFromRoot_Throws()
    {
        var root = InMemoryConfiguration.Build(
            ("ConnectionStrings:Other", "Data Source=other.db"),
            ("FeatureGate:Settings:Database:ConnectionStringName", "FeatureGate"),
            ("FeatureGate:Features:A:Type", "Boolean"),
            ("FeatureGate:Features:A:Value", "true"),
            ("FeatureGate:Features:A:Remote:Source", "Database"),
            ("FeatureGate:Features:A:Remote:Key", "a"));

        Should.Throw<InvalidFeatureDefinitionException>(() =>
                FeatureGateConfigurationReader.Read(root.GetSection("FeatureGate"), KnownSources, root))
            .Message.ShouldContain("'Database:ConnectionStringName' 'FeatureGate' is not found in 'ConnectionStrings'");
    }

    [Fact]
    public void Read_DatabaseConnectionStringNamePresentInRoot_IsAccepted()
    {
        var root = InMemoryConfiguration.Build(
            ("ConnectionStrings:FeatureGate", "Data Source=features.db"),
            ("FeatureGate:Settings:Database:ConnectionStringName", "FeatureGate"),
            ("FeatureGate:Features:A:Type", "Boolean"),
            ("FeatureGate:Features:A:Value", "true"),
            ("FeatureGate:Features:A:Remote:Source", "Database"),
            ("FeatureGate:Features:A:Remote:Key", "a"));

        Get(FeatureGateConfigurationReader.Read(root.GetSection("FeatureGate"), KnownSources, root), "A").IsRemote
            .ShouldBeTrue();
    }

    [Fact]
    public void Read_DatabaseInlineConnectionStringWithRoot_IsAccepted()
    {
        var root = InMemoryConfiguration.Build(
            ("FeatureGate:Features:A:Type", "Boolean"),
            ("FeatureGate:Features:A:Value", "true"),
            ("FeatureGate:Features:A:Remote:Source", "Database"),
            ("FeatureGate:Features:A:Remote:Key", "a"),
            ("FeatureGate:Features:A:Settings:Database:ConnectionString", "Data Source=a.db"));

        Get(FeatureGateConfigurationReader.Read(root.GetSection("FeatureGate"), KnownSources, root), "A").IsRemote
            .ShouldBeTrue();
    }

    [Fact]
    public void Read_DatabaseBothConnectionFieldsAtTheSameLevel_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Database:ConnectionString", "Data Source=a.db"),
            ("Settings:Database:ConnectionStringName", "FeatureGate"));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Errors.ShouldHaveSingleItem().ShouldContain("cannot both be set");
    }

    [Fact]
    public void Read_HttpFeature_DoesNotNeedDatabaseSettings()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Http:BaseUrl", "https://config.local"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"));

        Get(FeatureGateConfigurationReader.Read(section, KnownSources), "A").Settings.Database
            .ShouldBe(DatabaseSettings.Default);
    }

    [Fact]
    public void Read_SeveralFeaturesOfTheSameType_CoexistIndependently()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:Campaign:Type", "ScheduledSelector"),
            ("Features:Campaign:Default", "0"),
            ("Features:Campaign:Schedule:0:From", "2026-12-01T00:00:00Z"),
            ("Features:Campaign:Schedule:0:Value", "1"),
            ("Features:Promo:Type", "ScheduledSelector"),
            ("Features:Promo:Default", "10"),
            ("Features:Promo:Schedule:0:From", "2027-01-01T00:00:00Z"),
            ("Features:Promo:Schedule:0:To", "2027-02-01T00:00:00Z"),
            ("Features:Promo:Schedule:0:Value", "20"),
            ("Features:BetaUi:Type", "Percentage"),
            ("Features:BetaUi:Value", "25"),
            ("Features:BetaApi:Type", "Percentage"),
            ("Features:BetaApi:Value", "75"),
            ("Features:Pricing:Type", "Ranged"),
            ("Features:Pricing:Value:0", "50"),
            ("Features:Pricing:Value:1", "50"),
            ("Features:Shipping:Type", "Ranged"),
            ("Features:Shipping:Value:0", "10"),
            ("Features:Shipping:Value:1", "90"));

        var catalog = FeatureGateConfigurationReader.Read(section, KnownSources);

        catalog.Features.Count.ShouldBe(6);
        var at = new FixedEvaluationContext(0.3, new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
        ((IIntegerBehaviour)Get(catalog, "Campaign").Behaviour).Evaluate(at).ShouldBe(1);
        ((IIntegerBehaviour)Get(catalog, "Promo").Behaviour).Evaluate(at).ShouldBe(10);
        ((IBooleanBehaviour)Get(catalog, "BetaUi").Behaviour).Evaluate(at).ShouldBeFalse();
        ((IBooleanBehaviour)Get(catalog, "BetaApi").Behaviour).Evaluate(at).ShouldBeTrue();
        ((IIntegerBehaviour)Get(catalog, "Pricing").Behaviour).Evaluate(at).ShouldBe(1);
        ((IIntegerBehaviour)Get(catalog, "Shipping").Behaviour).Evaluate(at).ShouldBe(2);
    }

    [Fact]
    public void Read_HttpClient_FeatureWinsOverGlobal()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Http:BaseUrl", "https://config.local"),
            ("Settings:Http:Client", "Global"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"),
            ("Features:A:Settings:Http:Client", "Partner"),
            ("Features:B:Type", "Boolean"),
            ("Features:B:Value", "true"),
            ("Features:B:Remote:Source", "Http"),
            ("Features:B:Remote:Key", "b"));

        var catalog =
            FeatureGateConfigurationReader.Read(section, KnownSources, knownHttpClients: ["global", "PARTNER"]);

        Get(catalog, "A").Settings.Http.ClientName.ShouldBe("Partner");
        Get(catalog, "A").Settings.Http.BaseUrl.ShouldBe(new Uri("https://config.local"));
        Get(catalog, "B").Settings.Http.ClientName.ShouldBe("Global");
    }

    [Fact]
    public void Read_UnknownHttpClient_Throws()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Http:BaseUrl", "https://config.local"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"),
            ("Features:A:Settings:Http:Client", "Partner"));

        Should.Throw<InvalidFeatureDefinitionException>(() =>
                FeatureGateConfigurationReader.Read(section, KnownSources, knownHttpClients: ["Other"]))
            .Errors.ShouldHaveSingleItem().ShouldBe(
                "Feature 'A': 'Http:Client' 'Partner' is not registered. Declare it with AddFeatureGate(...).AddHttpClient(\"Partner\", ...) "
                + "or .UseExistingHttpClient(\"Partner\").");
    }

    [Fact]
    public void Read_HttpClient_IsNotCheckedForOtherSourcesOrWithoutAKnownList()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Http:BaseUrl", "https://config.local"),
            ("Settings:Http:Client", "Partner"),
            ("Settings:Database:ConnectionString", "Data Source=a.db"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Database"),
            ("Features:A:Remote:Key", "a"),
            ("Features:B:Type", "Boolean"),
            ("Features:B:Value", "true"));

        FeatureGateConfigurationReader.Read(section, KnownSources, knownHttpClients: []).Features.Count.ShouldBe(2);

        var http = InMemoryConfiguration.Section(
            ("Settings:Http:BaseUrl", "https://config.local"),
            ("Settings:Http:Client", "Partner"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"));

        Get(FeatureGateConfigurationReader.Read(http, KnownSources), "A").Settings.Http.ClientName.ShouldBe("Partner");
    }

    [Fact]
    public void Read_EmptyHttpClient_Throws()
    {
        var section = InMemoryConfiguration.Section(("Settings:Http:Client", ""));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain("'Http:Client' must not be empty");
    }

    [Fact]
    public void Read_OwnerAndExpiry_AreRead()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:Legacy:Type", "Percentage"),
            ("Features:Legacy:Value", "50"),
            ("Features:Legacy:Owner", "team-checkout"),
            ("Features:Legacy:ExpiresOn", "2027-01-01T00:00:00Z"),
            ("Features:Legacy:ExpiredValue", "false"),
            ("Features:Banner:Type", "ScheduledStringSelector"),
            ("Features:Banner:Default", "none"),
            ("Features:Banner:ExpiresOn", "2027-01-01T00:00:00Z"));

        var catalog = FeatureGateConfigurationReader.Read(section, KnownSources);

        var legacy = Get(catalog, "Legacy");
        legacy.Owner.ShouldBe("team-checkout");
        legacy.Expiry.ShouldNotBeNull().ExpiredBehaviour.ShouldBe(new BooleanBehaviour(false));
        Get(catalog, "Banner").Expiry.ShouldNotBeNull().ExpiredBehaviour.ShouldBe(new StringSelectorBehaviour("none"));
    }

    [Fact]
    public void Read_InvalidExpiry_IsReportedWithOtherErrors()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:ExpiresOn", "2027-01-01T00:00:00Z"),
            ("Features:B:Type", "Selector"),
            ("Features:B:Value", "1"),
            ("Features:B:ExpiredValue", "0"));

        var exception =
            Should.Throw<InvalidFeatureDefinitionException>(() =>
                FeatureGateConfigurationReader.Read(section, KnownSources));

        exception.Message.ShouldContain("Feature 'A': 'ExpiredValue' is required");
        exception.Message.ShouldContain("Feature 'B': 'ExpiredValue' is only allowed together with 'ExpiresOn'");
    }

    [Fact]
    public void Read_Fallback_FeatureThenGlobal()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Fallback:LastKnownGoodMaxAge", "00:30:00"),
            ("Settings:Http:BaseUrl", "https://flags.local"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"),
            ("Features:B:Type", "Boolean"),
            ("Features:B:Value", "true"),
            ("Features:B:Remote:Source", "Http"),
            ("Features:B:Remote:Key", "b"),
            ("Features:B:Settings:Fallback:LastKnownGoodMaxAge", "00:05:00"));

        var catalog = FeatureGateConfigurationReader.Read(section, KnownSources);

        Get(catalog, "A").Settings.Fallback.LastKnownGoodMaxAge.ShouldBe(TimeSpan.FromMinutes(30));
        Get(catalog, "B").Settings.Fallback.LastKnownGoodMaxAge.ShouldBe(TimeSpan.FromMinutes(5));
    }

    [Theory]
    [InlineData("soon", "must be a duration")]
    [InlineData("00:00:00", "must be greater than zero")]
    public void Read_InvalidFallback_Throws(string value, string message)
    {
        var section = InMemoryConfiguration.Section(("Settings:Fallback:LastKnownGoodMaxAge", value));

        Should
            .Throw<InvalidFeatureDefinitionException>(() => FeatureGateConfigurationReader.Read(section, KnownSources))
            .Message.ShouldContain(message);
    }

    [Fact]
    public void Read_JitterAndMaxBackoff_AreRead()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Polling:Jitter", "12.5"),
            ("Settings:Polling:MaxBackoff", "00:02:00"),
            ("Settings:Http:BaseUrl", "https://flags.local"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"),
            ("Features:A:Settings:Polling:Jitter", "0"));

        var polling = Get(FeatureGateConfigurationReader.Read(section, KnownSources), "A").Settings.Polling;

        polling.Jitter.ShouldBe(0m);
        polling.MaxBackoff.ShouldBe(TimeSpan.FromMinutes(2));
    }

    [Theory]
    [InlineData("ten", "'Polling:Jitter' must be a number")]
    [InlineData("60", "'Polling:Jitter' must be between 0 and 50")]
    public void Read_InvalidJitter_Throws(string jitter, string message)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                FeatureGateConfigurationReader.Read(InMemoryConfiguration.Section(("Settings:Polling:Jitter", jitter)),
                    KnownSources))
            .Message.ShouldContain(message);
    }
}
