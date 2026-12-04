using Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Configuration;

public class FeatureGateOptionsSetupTests
{
    [Fact]
    public void Configure_ValidSection_SetsCatalogAndClearsError()
    {
        var section = InMemoryConfiguration.Section(("Features:A:Type", "Boolean"), ("Features:A:Value", "true"));
        var setup = new FeatureGateOptionsSetup(section, []);
        var options = new FeatureGateOptions { Error = new InvalidFeatureDefinitionException("previous") };

        setup.Configure(options);

        options.Catalog!.Features.Count.ShouldBe(1);
        options.Error.ShouldBeNull();
    }

    [Fact]
    public void Configure_InvalidSection_SetsErrorAndClearsCatalog()
    {
        var section = InMemoryConfiguration.Section(("Features:A:Type", "Boolean"), ("Features:A:Value", "nope"));
        var setup = new FeatureGateOptionsSetup(section, []);
        var options = new FeatureGateOptions();

        setup.Configure(options);

        options.Catalog.ShouldBeNull();
        options.Error!.Message.ShouldContain("must be true or false");
    }

    [Fact]
    public void Configure_UsesRegisteredProviderNames()
    {
        var section = InMemoryConfiguration.Section(
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Custom"),
            ("Features:A:Remote:Key", "a"));
        var options = new FeatureGateOptions();

        new FeatureGateOptionsSetup(section, [new StubValueProvider("Custom", "true")]).Configure(options);
        options.Error.ShouldBeNull();

        new FeatureGateOptionsSetup(section, []).Configure(options);
        options.Error.ShouldNotBeNull();
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var section = InMemoryConfiguration.Section();

        Should.Throw<ArgumentNullException>(() => new FeatureGateOptionsSetup(null!, []));
        Should.Throw<ArgumentNullException>(() => new FeatureGateOptionsSetup(section, null!));
        Should.Throw<ArgumentNullException>(() => new FeatureGateOptionsSetup(section, []).Configure(null!));
    }

    [Fact]
    public void Configure_WithRoot_ChecksConnectionStringNames()
    {
        var root = InMemoryConfiguration.Build(
            ("FeatureGate:Settings:Database:ConnectionStringName", "Missing"),
            ("FeatureGate:Features:A:Type", "Boolean"),
            ("FeatureGate:Features:A:Value", "true"),
            ("FeatureGate:Features:A:Remote:Source", "Database"),
            ("FeatureGate:Features:A:Remote:Key", "a"));
        var options = new FeatureGateOptions();

        new FeatureGateOptionsSetup(root.GetSection("FeatureGate"), [new StubValueProvider("Database", "true")], root)
            .Configure(options);

        options.Error.ShouldNotBeNull().Message.ShouldContain("'Missing' is not found in 'ConnectionStrings'");
    }

    [Fact]
    public void Configure_WithKnownHttpClients_ChecksHttpClientNamesAtConfigureTime()
    {
        var section = InMemoryConfiguration.Section(
            ("Settings:Http:BaseUrl", "https://config.local"),
            ("Features:A:Type", "Boolean"),
            ("Features:A:Value", "true"),
            ("Features:A:Remote:Source", "Http"),
            ("Features:A:Remote:Key", "a"),
            ("Features:A:Settings:Http:Client", "Partner"));
        var declared = new List<string>();
        var options = new FeatureGateOptions();
        var providers = new[] { new StubValueProvider("Http", "true") };
        var setup = new FeatureGateOptionsSetup(section, providers, knownHttpClients: () => declared);

        setup.Configure(options);
        options.Error.ShouldNotBeNull().Message.ShouldContain("'Http:Client' 'Partner' is not registered");

        declared.Add("Partner");
        setup.Configure(options);
        options.Error.ShouldBeNull();
    }
}
