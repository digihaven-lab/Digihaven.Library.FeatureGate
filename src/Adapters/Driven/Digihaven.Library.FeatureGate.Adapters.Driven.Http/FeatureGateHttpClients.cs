using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Http;

/// <summary>
///     The HTTP clients the <c>Http</c> source can use, as declared in code:
///     the default client, clients owned by the feature gate (<c>AddHttpClient(name, ...)</c>) and clients reused from the
///     application (<c>UseExistingHttpClient(name)</c>). Names are case-insensitive.
///     Owned clients get a prefixed <c>IHttpClientFactory</c> name so they never collide with the application's clients.
/// </summary>
internal sealed class FeatureGateHttpClients
{
    public const string DefaultFactoryName = "Digihaven.Library.FeatureGate";
    private const string OwnedPrefix = DefaultFactoryName + ":";

    private readonly Dictionary<string, Declaration> _clients = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    public bool IsDefaultDeclared { get; private set; }

    /// <summary>Names of every declared named client (owned or shared).</summary>
    public IReadOnlyCollection<string> Names
    {
        get
        {
            lock (_lock)
            {
                return [.. _clients.Values.Select(c => c.Name)];
            }
        }
    }

    public static string OwnedFactoryName(string name)
    {
        return OwnedPrefix + name;
    }

    /// <exception cref="InvalidOperationException">The default client is already declared.</exception>
    public void DeclareDefault()
    {
        lock (_lock)
        {
            if (IsDefaultDeclared)
            {
                throw new InvalidOperationException(
                    "The default HTTP client is already declared: declare all its handlers in a single AddHttpClient call.");
            }

            IsDefaultDeclared = true;
        }
    }

    /// <summary>Declares a client owned by the feature gate and returns its factory name.</summary>
    /// <exception cref="InvalidOperationException">The name is already declared.</exception>
    public string DeclareOwned(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();

        lock (_lock)
        {
            if (_clients.TryGetValue(name, out var existing))
            {
                throw new InvalidOperationException(existing.Shared
                    ? $"HTTP client '{name}' is already declared with UseExistingHttpClient: a client is either declared by the "
                      + "feature gate (AddHttpClient) or reused from the application (UseExistingHttpClient), not both."
                    : $"HTTP client '{name}' is already declared: declare all its handlers in a single AddHttpClient call.");
            }

            _clients.Add(name, new Declaration(name, false));
            return OwnedFactoryName(name);
        }
    }

    /// <summary>Declares a client of the application, reused as is. Declaring it twice is a no-op.</summary>
    /// <exception cref="InvalidOperationException">The name is already declared with AddHttpClient.</exception>
    public void DeclareShared(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();

        lock (_lock)
        {
            if (_clients.TryGetValue(name, out var existing))
            {
                if (existing.Shared)
                {
                    return;
                }

                throw new InvalidOperationException(
                    $"HTTP client '{name}' is already declared with AddHttpClient: a client is either declared by the feature gate "
                    + "(AddHttpClient) or reused from the application (UseExistingHttpClient), not both.");
            }

            _clients.Add(name, new Declaration(name, true));
        }
    }

    /// <summary>
    ///     The <c>IHttpClientFactory</c> name of a client: the default client for null, the prefixed name for an owned client,
    ///     the name exactly as declared for a shared client.
    /// </summary>
    /// <exception cref="FeatureGateException">The client is not declared.</exception>
    public string FactoryName(string? clientName)
    {
        if (clientName is null)
        {
            return DefaultFactoryName;
        }

        lock (_lock)
        {
            return _clients.TryGetValue(clientName.Trim(), out var client)
                ? client.Shared ? client.Name : OwnedFactoryName(client.Name)
                : throw new FeatureGateException(
                    $"HTTP client '{clientName}' is not declared. Declare it with AddFeatureGate(...).AddHttpClient(\"{clientName}\", ...) "
                    + $"or .UseExistingHttpClient(\"{clientName}\").");
        }
    }

    private sealed record Declaration(string Name, bool Shared);
}
