using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;
using Digihaven.Library.FeatureGate.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.IntegrationTests.Testing;

/// <summary>The Testing package replacing the real gate of an application host, as an application's tests would do.</summary>
public class InMemoryFeatureGateHostTests
{
    [Fact]
    public async Task Host_WithInMemoryFeatureGate_ServesTheFakeAndStillStarts()
    {
        InMemoryFeatureGate? gate = null;
        using var host = await FeatureGateHost.StartAsync(
            new Dictionary<string, string?>
            {
                ["FeatureGate:Features:NewCheckout:Type"] = "Boolean",
                ["FeatureGate:Features:NewCheckout:Value"] = "false"
            },
            services: s => gate = s.AddInMemoryFeatureGate(g => g.WithBoolean("NewCheckout", true)));
        var resolved = host.Services.GetRequiredService<IFeatureGate>();
        var changes = new List<string>();
        resolved.Changed += (_, args) => changes.AddRange(args.Features);

        resolved.ShouldBeSameAs(gate);
        resolved.IsEnabled("NewCheckout").ShouldBeTrue();

        gate!.WithBoolean("NewCheckout", false);

        resolved.IsEnabled("NewCheckout").ShouldBeFalse();
        changes.ShouldBe(["NewCheckout"]);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }
}
