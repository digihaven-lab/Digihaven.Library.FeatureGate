using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public class EvaluationContextTests
{
    [Fact]
    public void Members_DelegateToPorts()
    {
        var random = Substitute.For<IRandomSource>();
        random.NextDouble().Returns(0.42);
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero));

        var context = new EvaluationContext(random, time);

        context.NextRoll().ShouldBe(0.42);
        context.UtcNow.ShouldBe(time.GetUtcNow());
        context.KeyedRoll.ShouldBeNull();
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => new EvaluationContext(null!, TimeProvider.System));
        Should.Throw<ArgumentNullException>(() => new EvaluationContext(Substitute.For<IRandomSource>(), null!));
    }
}
