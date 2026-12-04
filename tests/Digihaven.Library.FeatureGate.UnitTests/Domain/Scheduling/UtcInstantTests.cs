using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Scheduling;

public class UtcInstantTests
{
    [Theory]
    [InlineData("2026-12-01T10:30Z")]
    [InlineData("2026-12-01T10:30:00Z")]
    [InlineData("2026-12-01T10:30:00.000Z")]
    [InlineData(" 2026-12-01T10:30:00Z ")]
    public void Parse_IsoWithZ_ReturnsUtcInstant(string text)
    {
        var instant = UtcInstant.Parse(text, "From");

        instant.Value.ShouldBe(new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.Zero));
        instant.Value.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Theory]
    [InlineData("2026-12-01")]
    [InlineData("2026-12-01T10:30:00")]
    [InlineData("2026-12-01T10:30:00+01:00")]
    [InlineData("2026-12-01T10:30:00+00:00")]
    [InlineData("01/12/2026 10:30")]
    [InlineData("not a date")]
    public void Parse_NotStrictUtc_Throws(string text)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => UtcInstant.Parse(text, "Schedule[0]:From"))
            .Message.ShouldContain("'Schedule[0]:From'");
    }

    [Fact]
    public void Parse_Null_Throws()
    {
        Should.Throw<ArgumentNullException>(() => UtcInstant.Parse(null!, "From"));
    }

    [Fact]
    public void ToString_IsIsoWithZ()
    {
        UtcInstant.Parse("2026-12-01T10:30:15.5Z", "From").ToString().ShouldBe("2026-12-01T10:30:15.5Z");
    }

    [Fact]
    public void Equality_IsByValue()
    {
        UtcInstant.Parse("2026-12-01T10:30Z", "a").ShouldBe(UtcInstant.Parse("2026-12-01T10:30:00Z", "b"));
    }
}
