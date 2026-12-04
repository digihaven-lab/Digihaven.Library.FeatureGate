using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Registration;

/// <summary>StickyPercentage and StickyRanged read from a real configuration: stable per key, across hosts.</summary>
public class StickyFeatureTests
{
    private static readonly Dictionary<string, string?> Configuration = new()
    {
        ["FeatureGate:Features:NewSearch:Type"] = "StickyPercentage",
        ["FeatureGate:Features:NewSearch:Value"] = "30",
        ["FeatureGate:Features:Layout:Type"] = "StickyRanged",
        ["FeatureGate:Features:Layout:Value:0"] = "50",
        ["FeatureGate:Features:Layout:Value:1"] = "25",
        ["FeatureGate:Features:Layout:Value:2"] = "25"
    };

    private static readonly string[] Users = [.. Enumerable.Range(0, 2_000).Select(i => $"user-{i}")];

    [Fact]
    public async Task TwoHosts_GiveEveryKeyTheSameAnswer()
    {
        using var first = await FeatureGateHost.StartAsync(Configuration);
        using var second = await FeatureGateHost.StartAsync(Configuration);

        var firstAnswers = Users
            .Select(u => (first.Gate().IsEnabled("NewSearch", u), first.Gate().GetSelector("Layout", u))).ToList();
        var secondAnswers = Users
            .Select(u => (second.Gate().IsEnabled("NewSearch", u), second.Gate().GetSelector("Layout", u))).ToList();

        secondAnswers.ShouldBe(firstAnswers);
        ((double)firstAnswers.Count(a => a.Item1) / Users.Length).ShouldBe(0.30, 0.04);
        ((double)firstAnswers.Count(a => a.Item2 == 1) / Users.Length).ShouldBe(0.50, 0.04);
        await first.StopAsync(TestContext.Current.CancellationToken);
        await second.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task StickyFeature_ReadWithoutKey_Throws()
    {
        using var host = await FeatureGateHost.StartAsync(Configuration);

        Should.Throw<FeatureGateException>(() => host.Gate().IsEnabled("NewSearch")).Message
            .ShouldContain("IsEnabled(name, key)");
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
