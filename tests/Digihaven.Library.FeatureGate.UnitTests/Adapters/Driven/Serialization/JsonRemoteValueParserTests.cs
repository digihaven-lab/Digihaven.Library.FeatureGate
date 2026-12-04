using Digihaven.Library.FeatureGate.Adapters.Driven.Serialization;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Serialization;

public class JsonRemoteValueParserTests
{
    private static readonly Schedule<int> IntSchedule = new(0, []);
    private static readonly Schedule<string> StringSchedule = new("x", []);
    private readonly JsonRemoteValueParser _parser = new();

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("\"true\"", true)]
    public void Parse_Boolean(string payload, bool expected)
    {
        _parser.Parse(TestFeatures.Remote("A", new BooleanBehaviour(false)), payload)
            .ShouldBe(new BooleanBehaviour(expected));
    }

    [Fact]
    public void Parse_Percentage()
    {
        _parser.Parse(TestFeatures.Remote("A", new PercentageBehaviour(0)), "12.5")
            .ShouldBe(new PercentageBehaviour(12.5m));
    }

    [Fact]
    public void Parse_Ranged()
    {
        _parser.Parse(TestFeatures.Remote("A", new RangedBehaviour([100])), "[10, 60, 30]")
            .ShouldBeOfType<RangedBehaviour>().Weights.ShouldBe([10m, 60m, 30m]);
    }

    [Fact]
    public void Parse_SelectorAndStringSelector()
    {
        _parser.Parse(TestFeatures.Remote("A", new SelectorBehaviour(0)), "2").ShouldBe(new SelectorBehaviour(2));
        _parser.Parse(TestFeatures.Remote("B", new StringSelectorBehaviour("")), "\"dark\"")
            .ShouldBe(new StringSelectorBehaviour("dark"));
    }

    [Fact]
    public void Parse_ScheduledSelector_IsCaseInsensitive()
    {
        const string payload = """
                               {
                                 "default": 0,
                                 "schedule": [
                                   { "from": "2026-12-01T00:00:00Z", "to": "2026-12-24T00:00:00Z", "value": 1 },
                                   { "From": "2026-12-24T00:00:00Z", "Value": 2 }
                                 ]
                               }
                               """;

        var behaviour = _parser.Parse(TestFeatures.Remote("A", new ScheduledSelectorBehaviour(IntSchedule)), payload)
            .ShouldBeOfType<ScheduledSelectorBehaviour>();

        behaviour.Schedule.Default.ShouldBe(0);
        behaviour.Schedule.Windows.Select(w => w.Value).ShouldBe([1, 2]);
        behaviour.Schedule.Windows[1].IsOpenEnded.ShouldBeTrue();
    }

    [Fact]
    public void Parse_ScheduledStringSelector_WithoutSchedule_UsesDefault()
    {
        _parser.Parse(TestFeatures.Remote("A", new ScheduledStringSelectorBehaviour(StringSchedule)),
                """{ "Default": "none" }""")
            .ShouldBeOfType<ScheduledStringSelectorBehaviour>().Schedule.Default.ShouldBe("none");
    }

    [Fact]
    public void Parse_InvalidJson_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                _parser.Parse(TestFeatures.Remote("A", new SelectorBehaviour(0)), "{oops"))
            .Message.ShouldContain("Feature 'A': remote payload is not valid JSON");
    }

    [Theory]
    [InlineData("null", "Remote payload is null")]
    [InlineData("\"two\"", "must be an integer")]
    [InlineData("[1, 2]", "must be a single value")]
    public void Parse_WrongShape_IsRejected(string payload, string expected)
    {
        var exception = Should.Throw<InvalidFeatureDefinitionException>(() =>
            _parser.Parse(TestFeatures.Remote("A", new SelectorBehaviour(0)), payload));

        exception.Message.ShouldContain("Feature 'A': remote value rejected.");
        exception.Message.ShouldContain(expected);
    }

    [Fact]
    public void Parse_NestedObjectWhereScalarExpected_IsRejected()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                _parser.Parse(TestFeatures.Remote("A", new RangedBehaviour([100])), """[{ "a": 1 }]"""))
            .Message.ShouldContain("Expected a single value");
    }

    [Fact]
    public void Parse_NullScheduleEntry_IsRejected()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                _parser.Parse(TestFeatures.Remote("A", new ScheduledSelectorBehaviour(IntSchedule)),
                    """{ "Default": 0, "Schedule": [null] }"""))
            .Message.ShouldContain("'Schedule[0]:From' is required");
    }

    [Fact]
    public void Parse_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => _parser.Parse(null!, "1"));
        Should.Throw<ArgumentNullException>(() =>
            _parser.Parse(TestFeatures.Remote("A", new SelectorBehaviour(0)), null!));
    }
}
