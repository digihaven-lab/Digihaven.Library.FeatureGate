using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Settings;

public class PollingSettingsTests
{
    [Fact]
    public void Default_IsDisabledOneMinuteTenSeconds()
    {
        PollingSettings.Default.Enabled.ShouldBeFalse();
        PollingSettings.Default.Interval.ShouldBe(TimeSpan.FromMinutes(1));
        PollingSettings.Default.Timeout.ShouldBe(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData(0, 1, "Polling:Interval")]
    [InlineData(-1, 1, "Polling:Interval")]
    [InlineData(1, 0, "Polling:Timeout")]
    public void Constructor_NonPositiveDuration_Throws(int intervalSeconds, int timeoutSeconds, string expectedPath)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new PollingSettings(true, TimeSpan.FromSeconds(intervalSeconds), TimeSpan.FromSeconds(timeoutSeconds)))
            .Message.ShouldContain(expectedPath);
    }

    [Fact]
    public void Apply_Null_ReturnsSameInstance()
    {
        PollingSettings.Default.Apply(null).ShouldBeSameAs(PollingSettings.Default);
    }

    [Fact]
    public void Apply_PartialOverride_ReplacesOnlySetProperties()
    {
        var global = new PollingSettings(true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5));

        var effective = global.Apply(new PollingOverride(null, TimeSpan.FromSeconds(5), null));

        effective.ShouldBe(new PollingSettings(true, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Apply_FullOverride_ReplacesEverything()
    {
        var effective =
            PollingSettings.Default.Apply(new PollingOverride(true, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)));

        effective.Enabled.ShouldBeTrue();
        effective.Interval.ShouldBe(TimeSpan.FromSeconds(2));
        effective.Timeout.ShouldBe(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Default_JitterTenPercent_MaxBackoffFiveMinutes()
    {
        PollingSettings.Default.Jitter.ShouldBe(10m);
        PollingSettings.Default.MaxBackoff.ShouldBe(TimeSpan.FromMinutes(5));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(50.5)]
    public void Constructor_JitterOutOfRange_Throws(double jitter)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new PollingSettings(true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5), (decimal)jitter))
            .Message.ShouldContain("'Polling:Jitter' must be between 0 and 50");
    }

    [Fact]
    public void Constructor_NonPositiveMaxBackoff_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new PollingSettings(true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5), 10, TimeSpan.Zero))
            .Message.ShouldContain("'Polling:MaxBackoff' must be greater than zero");
    }

    [Fact]
    public void Apply_JitterAndMaxBackoff_ReplaceWhenSet()
    {
        var effective =
            PollingSettings.Default.Apply(new PollingOverride(null, null, null, 0, TimeSpan.FromMinutes(1)));

        effective.Jitter.ShouldBe(0m);
        effective.MaxBackoff.ShouldBe(TimeSpan.FromMinutes(1));
        effective.Apply(new PollingOverride(true, null, null)).Jitter.ShouldBe(0m);
    }

    [Theory]
    [InlineData(0.0, 30)] // no jitter for a roll of 0
    [InlineData(0.5, 28.5)] // 10% x 0.5 = 5% shorter
    [InlineData(0.99, 27.03)]
    public void NextDelay_NoFailure_IntervalShortenedByJitter(double roll, double expectedSeconds)
    {
        var polling = new PollingSettings(true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5));

        polling.NextDelay(0, roll).TotalSeconds.ShouldBe(expectedSeconds, 0.001);
    }

    [Theory]
    [InlineData(1, 60)]
    [InlineData(2, 120)]
    [InlineData(3, 240)]
    [InlineData(4, 300)] // capped by MaxBackoff
    [InlineData(1_000, 300)] // no overflow after a long outage
    public void NextDelay_ConsecutiveFailures_DoublesUpToMaxBackoff(int failures, double expectedSeconds)
    {
        var polling = new PollingSettings(true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5), 0,
            TimeSpan.FromMinutes(5));

        polling.NextDelay(failures, 0.5).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void NextDelay_MaxBackoffBelowInterval_KeepsInterval()
    {
        var polling = new PollingSettings(true, TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(5), 0,
            TimeSpan.FromMinutes(1));

        polling.NextDelay(3, 0).ShouldBe(TimeSpan.FromMinutes(10));
    }
}
