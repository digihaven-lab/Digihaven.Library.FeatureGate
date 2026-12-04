using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

/// <summary>Remote provider whose behaviour is a delegate; records every request.</summary>
internal sealed class StubValueProvider(string name, Func<RemoteValueRequest, CancellationToken, Task<string?>> fetch)
    : IFeatureValueProvider
{
    public StubValueProvider(string name, string? payload)
        : this(name, (_, _) => Task.FromResult(payload))
    {
    }

    public ConcurrentQueue<RemoteValueRequest> Requests { get; } = new();

    public string Name => name;

    public Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        return fetch(request, cancellationToken);
    }
}
