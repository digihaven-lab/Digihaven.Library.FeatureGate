using System.Reflection;
using Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;
using Digihaven.Library.FeatureGate.Adapters.Driven.Database;
using Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;
using Digihaven.Library.FeatureGate.Adapters.Driven.Http;
using Digihaven.Library.FeatureGate.Adapters.Driven.Randomness;
using Digihaven.Library.FeatureGate.Adapters.Driven.Serialization;
using Digihaven.Library.FeatureGate.Adapters.Driving.HealthChecks;
using Digihaven.Library.FeatureGate.Adapters.Driving.Hosting;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.AspNetCore;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Testing;

namespace Digihaven.Library.FeatureGate.ArchitectureTests;

/// <summary>The library assemblies, one per project, found through a type each of them owns.</summary>
internal static class LibraryAssemblies
{
    public const string Root = "Digihaven.Library.FeatureGate";

    public static Assembly DomainAssembly { get; } = typeof(FeatureType).Assembly;

    public static Assembly ApplicationAssembly { get; } = typeof(IFeatureGate).Assembly;

    public static Assembly MainAssembly { get; } = typeof(FeatureGateBuilder).Assembly;

    public static IReadOnlyList<Assembly> DrivingAdapterAssemblies { get; } =
    [
        typeof(PollingBackgroundService).Assembly,
        typeof(RemoteFreshnessHealthCheck).Assembly
    ];

    public static IReadOnlyList<Assembly> DrivenAdapterAssemblies { get; } =
    [
        typeof(FeatureGateConfigurationReader).Assembly,
        typeof(HttpFeatureValueProvider).Assembly,
        typeof(DatabaseFeatureValueProvider).Assembly,
        typeof(JsonRemoteValueParser).Assembly,
        typeof(SystemRandomSource).Assembly,
        typeof(LoggingFeatureGateDiagnostics).Assembly
    ];

    public static IReadOnlyList<Assembly> AdapterAssemblies { get; } =
        [.. DrivingAdapterAssemblies, .. DrivenAdapterAssemblies];

    /// <summary>The 11 assemblies bundled in the main package.</summary>
    public static IReadOnlyList<Assembly> AllAssemblies { get; } =
        [DomainAssembly, ApplicationAssembly, .. AdapterAssemblies, MainAssembly];

    /// <summary>Companion packages (src/Extensions): each one depends on the main package and uses its public API only.</summary>
    public static IReadOnlyList<Assembly> ExtensionAssemblies { get; } =
    [
        typeof(InMemoryFeatureGate).Assembly,
        typeof(FeatureGateAttribute).Assembly
    ];

    public static IReadOnlyList<Assembly> EveryLibraryAssembly { get; } = [.. AllAssemblies, .. ExtensionAssemblies];

    public static string Name(Assembly assembly)
    {
        return assembly.GetName().Name!;
    }

    /// <summary>
    ///     The FeatureGate assemblies <paramref name="assembly" /> references (compile-time references kept by the
    ///     compiler).
    /// </summary>
    public static IReadOnlyList<string> FeatureGateReferences(Assembly assembly)
    {
        return
        [
            .. assembly.GetReferencedAssemblies().Select(a => a.Name!)
                .Where(n => n.StartsWith(Root, StringComparison.Ordinal)).Order()
        ];
    }

    /// <summary>Every assembly name <paramref name="assembly" /> references.</summary>
    public static IReadOnlyList<string> References(Assembly assembly)
    {
        return [.. assembly.GetReferencedAssemblies().Select(a => a.Name!)];
    }

    public static TheoryData<string> Names(IEnumerable<Assembly> assemblies)
    {
        var data = new TheoryData<string>();
        foreach (var assembly in assemblies)
        {
            data.Add(Name(assembly));
        }

        return data;
    }

    public static Assembly ByName(string name)
    {
        return EveryLibraryAssembly.Single(a => Name(a) == name);
    }
}
