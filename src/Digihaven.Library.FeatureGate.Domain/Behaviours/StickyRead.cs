using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>The error raised when a sticky feature is read without a key.</summary>
internal static class StickyRead
{
    public static FeatureGateException KeyRequired(FeatureType type)
    {
        return new FeatureGateException(
            $"A {type} feature answers per key: read it with the overload that takes a key (a user id, a tenant...).");
    }
}
