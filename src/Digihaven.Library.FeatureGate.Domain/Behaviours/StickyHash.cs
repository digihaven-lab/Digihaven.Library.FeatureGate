using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     The roll of a sticky feature for a key: a number in [0, 1) that depends only on the feature name (case-insensitive)
///     and the key (case-sensitive). It is the same in every process, on every machine and in every version of the
///     library,
///     so a key keeps its answer across restarts and instances.
/// </summary>
/// <remarks>
///     SHA-256 of the UTF-8 bytes of <c>lowercase(name) + ":" + key</c>. The first 8 bytes, read big-endian, keep their
///     top
///     53 bits, which map exactly to a double in [0, 1). The feature name is part of the hash, so two features with the
///     same
///     percentage don't select the same keys. Changing this algorithm would move every key: never change it.
/// </remarks>
internal static class StickyHash
{
    private const int StackLimit = 256;
    private const double Scale = 1.0 / (1UL << 53);

    public static double Roll(FeatureName feature, string key)
    {
        ArgumentNullException.ThrowIfNull(feature);
        ArgumentNullException.ThrowIfNull(key);

        // lowercase(name) + ":" + key, built on the stack (on the heap only for very long keys).
        var name = feature.Value;
        var length = name.Length + 1 + key.Length;
        var text = length <= StackLimit ? stackalloc char[length] : new char[length];
        name.AsSpan().ToLowerInvariant(text);
        text[name.Length] = ':';
        key.AsSpan().CopyTo(text[(name.Length + 1)..]);

        var byteCount = Encoding.UTF8.GetByteCount(text);
        var bytes = byteCount <= StackLimit ? stackalloc byte[byteCount] : new byte[byteCount];
        Encoding.UTF8.GetBytes(text, bytes);

        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(bytes, hash);

        return (BinaryPrimitives.ReadUInt64BigEndian(hash) >> 11) * Scale;
    }
}
