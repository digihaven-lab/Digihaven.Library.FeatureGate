using System.Text;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Registration;

/// <summary>AddFeatureGate wired against a real JSON appsettings and a real host.</summary>
public class AppSettingsRegistrationTests
{
    private const string AppSettings = """
                                       {
                                         "FeatureGate": {
                                           "Features": {
                                             "NewCheckout": { "Type": "Boolean", "Value": true, "Description": "New checkout flow" },
                                             "BetaUi":      { "Type": "Percentage", "Value": 25 },
                                             "AlwaysOn":    { "Type": "Percentage", "Value": 100 },
                                             "Pricing":     { "Type": "Ranged", "Value": [10, 60, 30] },
                                             "ApiVersion":  { "Type": "Selector", "Value": 2 },
                                             "Theme":       { "Type": "StringSelector", "Value": "dark" },
                                             "Campaign": {
                                               "Type": "ScheduledSelector",
                                               "Default": 0,
                                               "Schedule": [
                                                 { "From": "2026-12-01T00:00:00Z", "To": "2026-12-24T00:00:00Z", "Value": 1 },
                                                 { "From": "2026-12-24T00:00:00Z", "To": "2027-01-01T00:00:00Z", "Value": 2 },
                                                 { "From": "2027-01-01T00:00:00Z", "Value": 3 }
                                               ]
                                             },
                                             "Banner": {
                                               "Type": "ScheduledStringSelector",
                                               "Default": "none",
                                               "Schedule": [ { "From": "2026-12-01T00:00:00Z", "To": "2026-12-26T00:00:00Z", "Value": "christmas" } ]
                                             }
                                           }
                                         }
                                       }
                                       """;

    private static Action<IConfigurationBuilder> Json(string json)
    {
        return c => c.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public async Task Host_WithAppSettingsJson_ServesEveryFeatureType()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero));
        using var host = FeatureGateHost.Build(Json(AppSettings), services: s => s.AddSingleton<TimeProvider>(time));
        await host.StartAsync(TestContext.Current.CancellationToken);
        var gate = host.Gate();

        gate.Features.Count.ShouldBe(8);
        gate.IsEnabled("NewCheckout").ShouldBeTrue();
        gate.GetDescription("NewCheckout").ShouldBe("New checkout flow");
        gate.IsEnabled("AlwaysOn").ShouldBeTrue();
        gate.GetSelector("ApiVersion").ShouldBe(2);
        gate.GetStringSelector("Theme").ShouldBe("dark");

        gate.GetSelector("Campaign").ShouldBe(0);
        gate.GetStringSelector("Banner").ShouldBe("none");
        time.SetUtcNow(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        gate.GetSelector("Campaign").ShouldBe(1);
        gate.GetStringSelector("Banner").ShouldBe("christmas");
        time.SetUtcNow(new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero));
        gate.GetSelector("Campaign").ShouldBe(2);
        time.SetUtcNow(new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero));
        gate.GetSelector("Campaign").ShouldBe(3);
        gate.GetStringSelector("Banner").ShouldBe("none");

        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Host_PercentageAndRanged_ArePureRandomPerCall()
    {
        using var host = FeatureGateHost.Build(Json(AppSettings));
        await host.StartAsync(TestContext.Current.CancellationToken);
        var gate = host.Gate();
        const int Draws = 20_000;

        var enabled = Enumerable.Range(0, Draws).Count(_ => gate.IsEnabled("BetaUi"));
        var buckets = Enumerable.Range(0, Draws).Select(_ => gate.GetSelector("Pricing")).GroupBy(b => b)
            .ToDictionary(g => g.Key, g => g.Count());

        ((double)enabled / Draws).ShouldBe(0.25, 0.02);
        buckets.Keys.Order().ShouldBe([1, 2, 3]);
        ((double)buckets[1] / Draws).ShouldBe(0.10, 0.02);
        ((double)buckets[2] / Draws).ShouldBe(0.60, 0.02);
        ((double)buckets[3] / Draws).ShouldBe(0.30, 0.02);

        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task HostStart_InvalidAppSettings_FailsFastWithEveryError()
    {
        const string invalid = """
                               {
                                 "FeatureGate": {
                                   "Features": {
                                     "Pricing":  { "Type": "Ranged", "Value": [10, 60] },
                                     "Campaign": { "Type": "ScheduledSelector", "Default": 0, "Schedule": [ { "From": "2026-12-01", "Value": 1 } ] },
                                     "Search":   { "Type": "Selector", "Value": 1, "Remote": { "Source": "Database", "Key": "search" } }
                                   }
                                 }
                               }
                               """;
        using var host = FeatureGateHost.Build(Json(invalid));

        var exception = await Should.ThrowAsync<InvalidFeatureDefinitionException>(() => host.StartAsync());

        exception.Errors.Count.ShouldBe(3);
        exception.Message.ShouldContain("must sum to 100");
        exception.Message.ShouldContain("is not a UTC date");
        exception.Message.ShouldContain("'Database' has no registered provider");
    }

    [Fact]
    public void WithoutHost_FeatureGateIsUsableFromServiceProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(AppSettings))).Build();
        var services = new ServiceCollection();
        services.AddFeatureGate(configuration);

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IFeatureGate>().GetSelector("ApiVersion").ShouldBe(2);
    }
}
