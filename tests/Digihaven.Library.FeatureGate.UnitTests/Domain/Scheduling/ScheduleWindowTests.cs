using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Scheduling;

public class ScheduleWindowTests
{
    private static UtcInstant At(string text)
    {
        return UtcInstant.Parse(text, "test");
    }

    [Theory]
    [InlineData("2026-12-01T00:00:00Z")]
    [InlineData("2026-11-01T00:00:00Z")]
    public void Constructor_ToNotAfterFrom_Throws(string to)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new ScheduleWindow<int>(At("2026-12-01T00:00:00Z"), At(to), 1))
            .Message.ShouldContain("must be before 'To'");
    }

    [Fact]
    public void Constructor_NullFrom_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new ScheduleWindow<int>(null!, null, 1));
    }

    [Theory]
    [InlineData("2026-11-30T23:59:59Z", false)]
    [InlineData("2026-12-01T00:00:00Z", true)]
    [InlineData("2026-12-23T23:59:59Z", true)]
    [InlineData("2026-12-24T00:00:00Z", false)]
    public void Contains_FromInclusiveToExclusive(string instant, bool expected)
    {
        var window = new ScheduleWindow<int>(At("2026-12-01T00:00:00Z"), At("2026-12-24T00:00:00Z"), 1);

        window.Contains(At(instant).Value).ShouldBe(expected);
        window.IsOpenEnded.ShouldBeFalse();
        window.Value.ShouldBe(1);
    }

    [Theory]
    [InlineData("2026-12-31T23:59:59Z", false)]
    [InlineData("2027-01-01T00:00:00Z", true)]
    [InlineData("2099-01-01T00:00:00Z", true)]
    public void Contains_OpenEnded_AppliesFromFromOnwards(string instant, bool expected)
    {
        var window = new ScheduleWindow<string>(At("2027-01-01T00:00:00Z"), null, "after");

        window.Contains(At(instant).Value).ShouldBe(expected);
        window.IsOpenEnded.ShouldBeTrue();
        window.To.ShouldBeNull();
    }

    [Fact]
    public void Equals_SameBoundsAndValue_AreEqual()
    {
        var first = new ScheduleWindow<string>(At("2026-12-01T00:00:00Z"), At("2026-12-24T00:00:00Z"), "christmas");
        var second = new ScheduleWindow<string>(At("2026-12-01T00:00:00Z"), At("2026-12-24T00:00:00Z"), "christmas");

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
        first.ShouldNotBe(new ScheduleWindow<string>(At("2026-12-01T00:00:00Z"), null, "christmas"));
        first.ShouldNotBe(new ScheduleWindow<string>(At("2026-12-01T00:00:00Z"), At("2026-12-24T00:00:00Z"), "other"));
    }
}
