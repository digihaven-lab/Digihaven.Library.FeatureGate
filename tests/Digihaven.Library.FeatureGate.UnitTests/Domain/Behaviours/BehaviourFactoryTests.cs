using System.Globalization;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class BehaviourFactoryTests
{
    private static readonly FixedEvaluationContext Context = new(0.5,
        DateTimeOffset.Parse("2026-12-10T00:00:00Z", CultureInfo.InvariantCulture));

    // Internal domain types can't appear in public theory signatures: the theories receive an index into these cases.
    private static readonly (IFeatureBehaviour Configured, string? ExpiredValue, IFeatureBehaviour Expected)[]
        ExpiredValueCases =
        [
            (new BooleanBehaviour(true), "false", new BooleanBehaviour(false)),
            (new PercentageBehaviour(25), "true", new BooleanBehaviour(true)),
            (new RangedBehaviour([10, 60, 30]), "3", new SelectorBehaviour(3)),
            (new SelectorBehaviour(2), "1", new SelectorBehaviour(1)),
            (new StringSelectorBehaviour("dark"), "light", new StringSelectorBehaviour("light")),
            (new ScheduledSelectorBehaviour(new Schedule<int>(7, [])), "4", new SelectorBehaviour(4)),
            (new ScheduledSelectorBehaviour(new Schedule<int>(7, [])), null, new SelectorBehaviour(7)),
            (new ScheduledStringSelectorBehaviour(new Schedule<string>("none", [])), "legacy",
                new StringSelectorBehaviour("legacy")),
            (new ScheduledStringSelectorBehaviour(new Schedule<string>("none", [])), null,
                new StringSelectorBehaviour("none"))
        ];

    private static readonly IFeatureBehaviour[] BehavioursRequiringExpiredValue =
    [
        new BooleanBehaviour(true), new PercentageBehaviour(25), new RangedBehaviour([100]), new SelectorBehaviour(1),
        new StringSelectorBehaviour("x")
    ];

    [Theory]
    [InlineData("true", true)]
    [InlineData("False", false)]
    public void Create_Boolean_ParsesValue(string text, bool expected)
    {
        var behaviour = BehaviourFactory.Create(FeatureType.Boolean, RawFeatureValue.Scalar(text));

        behaviour.ShouldBe(new BooleanBehaviour(expected));
    }

    [Theory]
    [InlineData("25", 25)]
    [InlineData("12.5", 12.5)]
    [InlineData(" 0 ", 0)]
    public void Create_Percentage_ParsesInvariantDecimal(string text, double expected)
    {
        var behaviour = BehaviourFactory.Create(FeatureType.Percentage, RawFeatureValue.Scalar(text));

        behaviour.ShouldBeOfType<PercentageBehaviour>().Percentage.ShouldBe((decimal)expected);
    }

    [Fact]
    public void Create_Ranged_ParsesWeights()
    {
        var behaviour = BehaviourFactory.Create(FeatureType.Ranged, RawFeatureValue.List(["10", "60", "30"]));

        behaviour.ShouldBeOfType<RangedBehaviour>().Weights.ShouldBe([10m, 60m, 30m]);
    }

    [Fact]
    public void Create_Selector_ParsesInteger()
    {
        BehaviourFactory.Create(FeatureType.Selector, RawFeatureValue.Scalar("-3")).ShouldBe(new SelectorBehaviour(-3));
    }

    [Fact]
    public void Create_StringSelector_KeepsText()
    {
        BehaviourFactory.Create(FeatureType.StringSelector, RawFeatureValue.Scalar("dark"))
            .ShouldBe(new StringSelectorBehaviour("dark"));
    }

    [Fact]
    public void Create_ScheduledSelector_BuildsSchedule()
    {
        var raw = RawFeatureValue.Scheduled("0",
        [
            new RawScheduleWindow("2026-12-01T00:00:00Z", "2026-12-24T00:00:00Z", "1"),
            new RawScheduleWindow("2026-12-24T00:00:00Z", null, "2")
        ]);

        var behaviour = BehaviourFactory.Create(FeatureType.ScheduledSelector, raw)
            .ShouldBeOfType<ScheduledSelectorBehaviour>();

        behaviour.Schedule.Default.ShouldBe(0);
        behaviour.Schedule.Windows.Count.ShouldBe(2);
        behaviour.Schedule.Windows[1].IsOpenEnded.ShouldBeTrue();
        behaviour.Evaluate(Context).ShouldBe(1);
    }

    [Fact]
    public void Create_ScheduledStringSelector_WithoutWindows_UsesDefault()
    {
        var behaviour = BehaviourFactory
            .Create(FeatureType.ScheduledStringSelector, RawFeatureValue.Scheduled("none", null))
            .ShouldBeOfType<ScheduledStringSelectorBehaviour>();

        behaviour.Evaluate(Context).ShouldBe("none");
    }

    [Theory]
    [InlineData(FeatureType.Boolean, "yes", "must be true or false")]
    [InlineData(FeatureType.Percentage, "abc", "must be a number")]
    [InlineData(FeatureType.Percentage, "150", "between 0 and 100")]
    [InlineData(FeatureType.Selector, "1.5", "must be an integer")]
    public void Create_InvalidScalar_Throws(FeatureType type, string text, string expectedMessage)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(type, RawFeatureValue.Scalar(text)))
            .Message.ShouldContain(expectedMessage);
    }

    [Theory]
    [InlineData(FeatureType.Boolean)]
    [InlineData(FeatureType.Selector)]
    [InlineData(FeatureType.StringSelector)]
    public void Create_MissingScalar_Throws(FeatureType type)
    {
        Should
            .Throw<InvalidFeatureDefinitionException>(() => BehaviourFactory.Create(type, RawFeatureValue.List(["1"])))
            .Message.ShouldContain("'Value' is required and must be a single value");
    }

    [Fact]
    public void Create_RangedWithoutList_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.Ranged, RawFeatureValue.Scalar("100")))
            .Message.ShouldContain("must be a list of weights");
    }

    [Fact]
    public void Create_RangedWithInvalidWeight_ReportsIndex()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.Ranged, RawFeatureValue.List(["50", "x"])))
            .Message.ShouldContain("'Value[1]' must be a number");
    }

    [Fact]
    public void Create_ScheduledWithoutDefault_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.ScheduledSelector, RawFeatureValue.Scheduled(null, [])))
            .Message.ShouldContain("'Default' is required");
    }

    [Fact]
    public void Create_ScheduledWithInvalidDefault_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.ScheduledSelector, RawFeatureValue.Scheduled("x", [])))
            .Message.ShouldContain("'Default' must be an integer");
    }

    [Theory]
    [InlineData(null, "1", "'Schedule[0]:From' is required")]
    [InlineData("2026-12-01T00:00:00Z", null, "'Schedule[0]:Value' is required")]
    [InlineData("2026-12-01", "1", "is not a UTC date")]
    [InlineData("2026-12-01T00:00:00Z", "x", "'Schedule[0]:Value' must be an integer")]
    public void Create_ScheduledWithInvalidWindow_Throws(string? from, string? value, string expectedMessage)
    {
        var raw = RawFeatureValue.Scheduled("0", [new RawScheduleWindow(from, null, value)]);

        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.ScheduledSelector, raw))
            .Message.ShouldContain(expectedMessage);
    }

    [Fact]
    public void Create_ScheduledWithNonUtcTo_Throws()
    {
        var raw = RawFeatureValue.Scheduled("0",
            [new RawScheduleWindow("2026-12-01T00:00:00Z", "2026-12-02T00:00:00+01:00", "1")]);

        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.ScheduledSelector, raw))
            .Message.ShouldContain("'Schedule[0]:To'");
    }

    [Fact]
    public void Create_UnsupportedType_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create((FeatureType)99, RawFeatureValue.Scalar("1")))
            .Message.ShouldContain("is not supported");
    }

    [Fact]
    public void Create_NullRaw_Throws()
    {
        Should.Throw<ArgumentNullException>(() => BehaviourFactory.Create(FeatureType.Boolean, null!));
    }

    public static TheoryData<int> ExpiredValueCaseIndexes()
    {
        return new TheoryData<int>(Enumerable.Range(0, ExpiredValueCases.Length));
    }

    public static TheoryData<int> BehavioursRequiringExpiredValueIndexes()
    {
        return new TheoryData<int>(Enumerable.Range(0, BehavioursRequiringExpiredValue.Length));
    }

    [Fact]
    public void CreateExpiry_NeitherKey_ReturnsNull()
    {
        BehaviourFactory.CreateExpiry(new BooleanBehaviour(true), null, null).ShouldBeNull();
    }

    [Fact]
    public void CreateExpiry_ExpiredValueWithoutExpiresOn_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(new BooleanBehaviour(true), null, "false"))
            .Message.ShouldContain("only allowed together with 'ExpiresOn'");
    }

    [Fact]
    public void CreateExpiry_LocalDate_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(new BooleanBehaviour(true), "2027-01-01T00:00:00", "false"))
            .Message.ShouldContain("'ExpiresOn'");
    }

    [Theory]
    [MemberData(nameof(ExpiredValueCaseIndexes))]
    public void CreateExpiry_BuildsFixedBehaviourOfTheResultKind(int index)
    {
        var (configured, expiredValue, expected) = ExpiredValueCases[index];

        var expiry = BehaviourFactory.CreateExpiry(configured, "2027-01-01T00:00:00Z", expiredValue).ShouldNotBeNull();

        expiry.ExpiresOn.Value.ShouldBe(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        expiry.ExpiredBehaviour.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(BehavioursRequiringExpiredValueIndexes))]
    public void CreateExpiry_MissingExpiredValue_Throws(int index)
    {
        var configured = BehavioursRequiringExpiredValue[index];

        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(configured, "2027-01-01T00:00:00Z", null))
            .Message.ShouldContain("'ExpiredValue' is required");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("4")]
    public void CreateExpiry_RangedBucketOutOfRange_Throws(string expiredValue)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(new RangedBehaviour([10, 60, 30]), "2027-01-01T00:00:00Z", expiredValue))
            .Message.ShouldContain("between 1 and 3");
    }

    [Fact]
    public void CreateExpiry_ValueOfWrongShape_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(new BooleanBehaviour(true), "2027-01-01T00:00:00Z", "1"))
            .Message.ShouldContain("'ExpiredValue' must be true or false");
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(new SelectorBehaviour(1), "2027-01-01T00:00:00Z", "x"))
            .Message.ShouldContain("'ExpiredValue' must be an integer");
    }

    [Fact]
    public void CreateExpiry_NullConfigured_Throws()
    {
        Should.Throw<ArgumentNullException>(() => BehaviourFactory.CreateExpiry(null!, null, null));
    }

    [Fact]
    public void Create_StickyTypes_ParseLikeTheirRandomCounterparts()
    {
        BehaviourFactory.Create(FeatureType.StickyPercentage, RawFeatureValue.Scalar("12.5"))
            .ShouldBe(new StickyPercentageBehaviour(12.5m));
        BehaviourFactory.Create(FeatureType.StickyRanged, RawFeatureValue.List(["30", "70"]))
            .ShouldBe(new StickyRangedBehaviour([30, 70]));
    }

    [Fact]
    public void Create_StickyRanged_InvalidWeight_ReportsItsPosition()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.Create(FeatureType.StickyRanged, RawFeatureValue.List(["50", "x"])))
            .Message.ShouldContain("'Value[1]' must be a number");
    }

    [Fact]
    public void CreateExpiry_StickyTypes_UseTheirResultKind()
    {
        BehaviourFactory.CreateExpiry(new StickyPercentageBehaviour(10), "2027-01-01T00:00:00Z", "true")!
            .ExpiredBehaviour.ShouldBe(new BooleanBehaviour(true));
        BehaviourFactory.CreateExpiry(new StickyRangedBehaviour([50, 50]), "2027-01-01T00:00:00Z", "2")!
            .ExpiredBehaviour.ShouldBe(new SelectorBehaviour(2));
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                BehaviourFactory.CreateExpiry(new StickyRangedBehaviour([50, 50]), "2027-01-01T00:00:00Z", "3"))
            .Message.ShouldContain("between 1 and 2");
    }
}
