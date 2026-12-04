using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Scheduling;

public class ScheduleTests
{
    private static UtcInstant At(string text)
    {
        return UtcInstant.Parse(text, "test");
    }

    private static ScheduleWindow<int> Window(string from, string? to, int value)
    {
        return new ScheduleWindow<int>(At(from), to is null ? null : At(to), value);
    }

    [Theory]
    [InlineData("2026-11-01T00:00:00Z", 0)] // before the first window
    [InlineData("2026-12-01T00:00:00Z", 1)]
    [InlineData("2026-12-10T00:00:00Z", 0)] // gap
    [InlineData("2026-12-24T00:00:00Z", 2)]
    [InlineData("2027-01-01T00:00:00Z", 3)] // open-ended last window
    [InlineData("2040-01-01T00:00:00Z", 3)]
    public void Resolve_ReturnsWindowValueOrDefault(string instant, int expected)
    {
        var schedule = new Schedule<int>(0,
        [
            Window("2027-01-01T00:00:00Z", null, 3), // declared out of order on purpose
            Window("2026-12-01T00:00:00Z", "2026-12-10T00:00:00Z", 1),
            Window("2026-12-24T00:00:00Z", "2027-01-01T00:00:00Z", 2)
        ]);

        schedule.Resolve(At(instant).Value).ShouldBe(expected);
        schedule.Windows.Select(w => w.Value).ShouldBe([1, 2, 3]);
        schedule.Default.ShouldBe(0);
    }

    [Fact]
    public void Resolve_AfterClosedLastWindow_ReturnsDefault()
    {
        var schedule = new Schedule<int>(-1, [Window("2026-12-01T00:00:00Z", "2026-12-02T00:00:00Z", 1)]);

        schedule.Resolve(At("2026-12-02T00:00:00Z").Value).ShouldBe(-1);
    }

    [Fact]
    public void Resolve_NoWindow_ReturnsDefault()
    {
        new Schedule<string>("none", []).Resolve(DateTimeOffset.UnixEpoch).ShouldBe("none");
    }

    [Fact]
    public void Constructor_OpenEndedWindowNotLast_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new Schedule<int>(0,
            [
                Window("2026-12-01T00:00:00Z", null, 1),
                Window("2027-01-01T00:00:00Z", "2027-02-01T00:00:00Z", 2)
            ]))
            .Message.ShouldContain("Only the last schedule window may omit 'To'");
    }

    [Fact]
    public void Constructor_OverlappingWindows_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new Schedule<int>(0,
            [
                Window("2026-12-01T00:00:00Z", "2026-12-15T00:00:00Z", 1),
                Window("2026-12-10T00:00:00Z", "2026-12-20T00:00:00Z", 2)
            ]))
            .Message.ShouldContain("overlap");
    }

    [Fact]
    public void Constructor_AdjacentWindows_AreAllowed()
    {
        var schedule = new Schedule<int>(0,
        [
            Window("2026-12-01T00:00:00Z", "2026-12-24T00:00:00Z", 1),
            Window("2026-12-24T00:00:00Z", null, 2)
        ]);

        schedule.Windows.Count.ShouldBe(2);
    }

    [Fact]
    public void Constructor_NullWindows_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new Schedule<int>(0, null!));
    }

    [Fact]
    public void Equals_SameDefaultAndWindows_AreEqual()
    {
        var first = new Schedule<int>(0,
            [Window("2026-12-01T00:00:00Z", "2026-12-24T00:00:00Z", 1), Window("2027-01-01T00:00:00Z", null, 2)]);
        var second = new Schedule<int>(0,
            [Window("2027-01-01T00:00:00Z", null, 2), Window("2026-12-01T00:00:00Z", "2026-12-24T00:00:00Z", 1)]);

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentDefault_AreNotEqual()
    {
        var windows = new[] { Window("2026-12-01T00:00:00Z", null, 1) };

        new Schedule<int>(0, windows).ShouldNotBe(new Schedule<int>(5, windows));
    }

    [Fact]
    public void Equals_DifferentWindows_AreNotEqual()
    {
        var first = new Schedule<int>(0, [Window("2026-12-01T00:00:00Z", null, 1)]);

        first.ShouldNotBe(new Schedule<int>(0, [Window("2026-12-01T00:00:00Z", null, 2)]));
        first.ShouldNotBe(new Schedule<int>(0, []));
    }

    [Fact]
    public void Equals_Null_IsFalse()
    {
        new Schedule<int>(0, []).Equals(null).ShouldBeFalse();
    }
}
