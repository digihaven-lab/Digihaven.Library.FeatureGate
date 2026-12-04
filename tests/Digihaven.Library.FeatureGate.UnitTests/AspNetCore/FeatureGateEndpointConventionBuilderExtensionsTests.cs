using Digihaven.Library.FeatureGate.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Digihaven.Library.FeatureGate.UnitTests.AspNetCore;

public class FeatureGateEndpointConventionBuilderExtensionsTests
{
    [Fact]
    public void RequireFeature_AddsOneEndpointFilter()
    {
        var builder = new RecordingBuilder();

        builder.RequireFeature("NewCheckout", "Other").ShouldBeSameAs(builder);

        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/"), 0);
        builder.Conventions.ShouldHaveSingleItem()(endpoint);
        endpoint.FilterFactories.ShouldHaveSingleItem();
    }

    [Fact]
    public void RequireFeature_InvalidArguments_Throw()
    {
#pragma warning disable CS8631 // The type cannot be used as type parameter in the generic type or method. Nullability of type argument doesn't match constraint type.
        Should.Throw<ArgumentNullException>(() => ((RecordingBuilder)null!).RequireFeature("A"));
#pragma warning restore CS8631 // The type cannot be used as type parameter in the generic type or method. Nullability of type argument doesn't match constraint type.
        Should.Throw<ArgumentException>(() => new RecordingBuilder().RequireFeature());
    }

    private sealed class RecordingBuilder : IEndpointConventionBuilder
    {
        public List<Action<EndpointBuilder>> Conventions { get; } = [];

        public void Add(Action<EndpointBuilder> convention)
        {
            Conventions.Add(convention);
        }
    }
}
