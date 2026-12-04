using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Settings;

public class HttpSettingsTests
{
    [Fact]
    public void Default_HasNoBaseUrl()
    {
        HttpSettings.Default.BaseUrl.ShouldBeNull();
    }

    [Theory]
    [InlineData("http://config.local/features")]
    [InlineData("https://config.local")]
    public void Constructor_HttpOrHttps_IsAccepted(string url)
    {
        new HttpSettings(new Uri(url)).BaseUrl.ShouldBe(new Uri(url));
    }

    [Theory]
    [InlineData("ftp://config.local")]
    [InlineData("/relative/path")]
    public void Constructor_OtherSchemeOrRelative_Throws(string url)
    {
        Should
            .Throw<InvalidFeatureDefinitionException>(() => new HttpSettings(new Uri(url, UriKind.RelativeOrAbsolute)))
            .Message.ShouldContain("Http:BaseUrl");
    }

    [Fact]
    public void Apply_NullOrUnsetOverride_ReturnsSameInstance()
    {
        var settings = new HttpSettings(new Uri("https://a.local"));

        settings.Apply(null).ShouldBeSameAs(settings);
        settings.Apply(new HttpOverride(null)).ShouldBeSameAs(settings);
    }

    [Fact]
    public void Apply_SetOverride_ReplacesBaseUrl()
    {
        new HttpSettings(new Uri("https://a.local")).Apply(new HttpOverride(new Uri("https://b.local")))
            .BaseUrl.ShouldBe(new Uri("https://b.local"));
    }

    [Fact]
    public void Constructor_ClientName_IsOptionalAndTrimmed()
    {
        HttpSettings.Default.ClientName.ShouldBeNull();
        new HttpSettings(null, " Partner ").ClientName.ShouldBe("Partner");
    }

    [Fact]
    public void Constructor_EmptyClientName_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new HttpSettings(null, " "))
            .Message.ShouldContain("'Http:Client' must not be empty");
    }

    [Fact]
    public void Apply_BaseUrlAndClientName_AreReplacedIndependently()
    {
        var global = new HttpSettings(new Uri("https://a.local"), "Global");

        var clientOnly = global.Apply(new HttpOverride(null, "Feature"));
        clientOnly.BaseUrl.ShouldBe(new Uri("https://a.local"));
        clientOnly.ClientName.ShouldBe("Feature");

        var urlOnly = global.Apply(new HttpOverride(new Uri("https://b.local")));
        urlOnly.BaseUrl.ShouldBe(new Uri("https://b.local"));
        urlOnly.ClientName.ShouldBe("Global");
    }
}
