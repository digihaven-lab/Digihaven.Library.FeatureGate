using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Registration;

/// <summary><c>Owner</c>, <c>ExpiresOn</c> and <c>ExpiredValue</c> read from a real configuration, inside a real host.</summary>
public class FeatureExpiryTests
{
    [Fact]
    public async Task Host_FeaturePastExpiresOn_ReturnsExpiredValue()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));
        using var host = await FeatureGateHost.StartAsync(
            new Dictionary<string, string?>
            {
                ["FeatureGate:Features:LegacyCheckout:Type"] = "Percentage",
                ["FeatureGate:Features:LegacyCheckout:Value"] = "100",
                ["FeatureGate:Features:LegacyCheckout:Owner"] = "team-checkout",
                ["FeatureGate:Features:LegacyCheckout:ExpiresOn"] = "2027-01-01T00:00:00Z",
                ["FeatureGate:Features:LegacyCheckout:ExpiredValue"] = "false",
                ["FeatureGate:Features:Banner:Type"] = "ScheduledStringSelector",
                ["FeatureGate:Features:Banner:Default"] = "none",
                ["FeatureGate:Features:Banner:Schedule:0:From"] = "2026-12-01T00:00:00Z",
                ["FeatureGate:Features:Banner:Schedule:0:Value"] = "christmas",
                ["FeatureGate:Features:Banner:ExpiresOn"] = "2027-01-01T00:00:00Z"
            },
            services: s => s.AddSingleton<TimeProvider>(time));
        var gate = host.Gate();

        gate.IsEnabled("LegacyCheckout").ShouldBeTrue();
        gate.GetStringSelector("Banner").ShouldBe("christmas");

        time.Advance(TimeSpan.FromHours(1));

        gate.IsEnabled("LegacyCheckout").ShouldBeFalse();
        gate.GetStringSelector("Banner").ShouldBe("none"); // scheduled types fall back to their Default
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Host_ExpiresOnWithoutExpiredValue_FailsAtStartup()
    {
        using var host = FeatureGateHost.Build(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FeatureGate:Features:Legacy:Type"] = "Boolean",
            ["FeatureGate:Features:Legacy:Value"] = "true",
            ["FeatureGate:Features:Legacy:ExpiresOn"] = "2027-01-01T00:00:00Z"
        }));

        var exception =
            await Should.ThrowAsync<InvalidFeatureDefinitionException>(() =>
                host.StartAsync(TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("Feature 'Legacy': 'ExpiredValue' is required when 'ExpiresOn' is set.");
    }
}
