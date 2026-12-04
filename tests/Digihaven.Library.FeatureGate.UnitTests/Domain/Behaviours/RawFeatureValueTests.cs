using Digihaven.Library.FeatureGate.Domain.Behaviours;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class RawFeatureValueTests
{
    [Fact]
    public void Constructor_CopiesLists()
    {
        var values = new List<string?> { "1" };
        var schedule = new List<RawScheduleWindow> { new("a", "b", "c") };

        var raw = new RawFeatureValue("v", values, "d", schedule);
        values.Add("2");
        schedule.Clear();

        raw.Value.ShouldBe("v");
        raw.Values.ShouldBe(["1"]);
        raw.Default.ShouldBe("d");
        raw.Schedule!.Count.ShouldBe(1);
        raw.Schedule[0].From.ShouldBe("a");
        raw.Schedule[0].To.ShouldBe("b");
        raw.Schedule[0].Value.ShouldBe("c");
    }

    [Fact]
    public void Factories_SetOnlyTheirShape()
    {
        RawFeatureValue.Scalar("x").Values.ShouldBeNull();
        RawFeatureValue.List(["1"]).Value.ShouldBeNull();
        RawFeatureValue.Scheduled("d", null).Schedule.ShouldBeNull();
    }
}
