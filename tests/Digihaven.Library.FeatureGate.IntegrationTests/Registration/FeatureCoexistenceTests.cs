using System.Text;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Registration;

/// <summary>
///     Several features of the same type are independent; one name is one feature.
///     Also documents how layered configuration sources merge a feature (key by key, arrays by index).
/// </summary>
public class FeatureCoexistenceTests
{
    private const string SameTypes = """
                                     {
                                       "FeatureGate": {
                                         "Features": {
                                           "Campaign": {
                                             "Type": "ScheduledSelector", "Default": 0,
                                             "Schedule": [ { "From": "2026-12-01T00:00:00Z", "To": "2026-12-24T00:00:00Z", "Value": 1 } ]
                                           },
                                           "Promo": {
                                             "Type": "ScheduledSelector", "Default": 10,
                                             "Schedule": [ { "From": "2026-12-10T00:00:00Z", "Value": 20 } ]
                                           },
                                           "Banner": {
                                             "Type": "ScheduledStringSelector", "Default": "none",
                                             "Schedule": [ { "From": "2026-12-01T00:00:00Z", "To": "2026-12-26T00:00:00Z", "Value": "christmas" } ]
                                           },
                                           "Footer": {
                                             "Type": "ScheduledStringSelector", "Default": "plain",
                                             "Schedule": [ { "From": "2027-01-01T00:00:00Z", "Value": "new-year" } ]
                                           },
                                           "AlwaysOn":  { "Type": "Percentage", "Value": 100 },
                                           "NeverOn":   { "Type": "Percentage", "Value": 0 }
                                         }
                                       }
                                     }
                                     """;

    private static Action<IConfigurationBuilder> Json(params string[] layers)
    {
        return c =>
        {
            foreach (var layer in layers)
            {
                c.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(layer)));
            }
        };
    }

    [Fact]
    public async Task SeveralFeaturesOfTheSameType_AreIndependent()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        using var host = FeatureGateHost.Build(Json(SameTypes), services: s => s.AddSingleton<TimeProvider>(time));
        await host.StartAsync(TestContext.Current.CancellationToken);
        var gate = host.Gate();

        gate.GetSelector("Campaign").ShouldBe(1);
        gate.GetSelector("Promo").ShouldBe(10);
        gate.GetStringSelector("Banner").ShouldBe("christmas");
        gate.GetStringSelector("Footer").ShouldBe("plain");
        gate.IsEnabled("AlwaysOn").ShouldBeTrue();
        gate.IsEnabled("NeverOn").ShouldBeFalse();

        time.SetUtcNow(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
        gate.GetSelector("Campaign").ShouldBe(1);
        gate.GetSelector("Promo").ShouldBe(20);

        time.SetUtcNow(new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero));
        gate.GetSelector("Campaign").ShouldBe(0);
        gate.GetSelector("Promo").ShouldBe(20);
        gate.GetStringSelector("Banner").ShouldBe("none");
        gate.GetStringSelector("Footer").ShouldBe("new-year");

        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void SameNameTwiceInOneJsonFile_IsRejected()
    {
        const string duplicate = """
                                 {
                                   "FeatureGate": {
                                     "Features": {
                                       "Campaign": { "Type": "Selector", "Value": 1 },
                                       "campaign": { "Type": "Selector", "Value": 2 }
                                     }
                                   }
                                 }
                                 """;

        Should.Throw<FormatException>(() => FeatureGateHost.Build(Json(duplicate))).Message
            .ShouldContain("duplicate key");
    }

    [Fact]
    public async Task SameFeatureInTwoSources_ArraysAreMergedByIndex()
    {
        const string appSettings = """
                                   {
                                     "FeatureGate": {
                                       "Features": {
                                         "Campaign": {
                                           "Type": "ScheduledSelector", "Default": 0,
                                           "Schedule": [
                                             { "From": "2026-12-01T00:00:00Z", "To": "2026-12-10T00:00:00Z", "Value": 1 },
                                             { "From": "2026-12-10T00:00:00Z", "To": "2026-12-20T00:00:00Z", "Value": 2 }
                                           ]
                                         }
                                       }
                                     }
                                   }
                                   """;
        const string production = """
                                  {
                                    "FeatureGate": {
                                      "Features": {
                                        "Campaign": {
                                          "Schedule": [ { "From": "2026-11-01T00:00:00Z", "To": "2026-11-10T00:00:00Z", "Value": 9 } ]
                                        }
                                      }
                                    }
                                  }
                                  """;
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 5, 0, 0, 0, TimeSpan.Zero));
        using var host = FeatureGateHost.Build(Json(appSettings, production),
            services: s => s.AddSingleton<TimeProvider>(time));
        await host.StartAsync(TestContext.Current.CancellationToken);
        var gate = host.Gate();

        gate.GetSelector("Campaign").ShouldBe(9);

        // The override replaced window 0 only: window 1 of appsettings.json is still there.
        time.SetUtcNow(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
        gate.GetSelector("Campaign").ShouldBe(2);

        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
