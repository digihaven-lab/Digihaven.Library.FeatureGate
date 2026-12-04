using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public class KeyedEvaluationContextTests
{
    [Fact]
    public void Members_DelegateToTheSharedContext_ExceptTheKeyedRoll()
    {
        var now = new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero);
        var inner = new FixedEvaluationContext(0.4, now);

        var context = new KeyedEvaluationContext(inner, 0.7);

        context.KeyedRoll.ShouldBe(0.7);
        context.UtcNow.ShouldBe(now);
        context.NextRoll().ShouldBe(0.4);
        inner.RollCount.ShouldBe(1);
    }

    [Fact]
    public void Constructor_NullInner_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new KeyedEvaluationContext(null!, 0.5));
    }
}
