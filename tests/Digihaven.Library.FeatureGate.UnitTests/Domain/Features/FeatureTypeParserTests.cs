using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Features;

public class FeatureTypeParserTests
{
    [Theory]
    [InlineData("Boolean", FeatureType.Boolean)]
    [InlineData("percentage", FeatureType.Percentage)]
    [InlineData("RANGED", FeatureType.Ranged)]
    [InlineData(" Selector ", FeatureType.Selector)]
    [InlineData("StringSelector", FeatureType.StringSelector)]
    [InlineData("ScheduledSelector", FeatureType.ScheduledSelector)]
    [InlineData("ScheduledStringSelector", FeatureType.ScheduledStringSelector)]
    public void Parse_KnownName_ReturnsType(string text, FeatureType expected)
    {
        FeatureTypeParser.Parse(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Parse_Missing_ThrowsRequired(string? text)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => FeatureTypeParser.Parse(text))
            .Message.ShouldContain("'Type' is required");
    }

    [Theory]
    [InlineData("Toggle")]
    [InlineData("3")]
    public void Parse_UnknownOrNumeric_ThrowsUnknown(string text)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => FeatureTypeParser.Parse(text))
            .Message.ShouldContain("is unknown");
    }
}
