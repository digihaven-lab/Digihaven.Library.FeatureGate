using System.Text.Json;
using System.Text.Json.Nodes;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Serialization;

/// <summary>
///     Parses a remote JSON payload: a scalar (<c>true</c>, <c>25</c>, <c>"dark"</c>), an array of weights,
///     or a <c>{"Default":..., "Schedule":[...]}</c> object. Validation is the same as for appsettings.
/// </summary>
internal sealed class JsonRemoteValueParser : IRemoteValueParser
{
    private static readonly JsonNodeOptions NodeOptions = new() { PropertyNameCaseInsensitive = true };

    public IFeatureBehaviour Parse(Feature feature, string payload)
    {
        ArgumentNullException.ThrowIfNull(feature);
        ArgumentNullException.ThrowIfNull(payload);

        try
        {
            return BehaviourFactory.Create(feature.Type, ToRawValue(JsonNode.Parse(payload, NodeOptions)));
        }
        catch (JsonException exception)
        {
            throw new InvalidFeatureDefinitionException(
                $"Feature '{feature.Name}': remote payload is not valid JSON. {exception.Message}");
        }
        catch (InvalidFeatureDefinitionException exception)
        {
            throw new InvalidFeatureDefinitionException(
                $"Feature '{feature.Name}': remote value rejected. {exception.Message}");
        }
    }

    private static RawFeatureValue ToRawValue(JsonNode? node)
    {
        return node switch
        {
            JsonArray array => RawFeatureValue.List([.. array.Select(ToScalar)]),
            JsonObject obj => RawFeatureValue.Scheduled(
                ToScalar(obj["Default"]),
                obj["Schedule"] is JsonArray windows
                    ?
                    [
                        .. windows.Select(w =>
                            new RawScheduleWindow(ToScalar(w?["From"]), ToScalar(w?["To"]), ToScalar(w?["Value"])))
                    ]
                    : null),
            JsonValue value => RawFeatureValue.Scalar(ToScalar(value)),
            _ => throw new InvalidFeatureDefinitionException("Remote payload is null.")
        };
    }

    private static string? ToScalar(JsonNode? node)
    {
        return node switch
        {
            null => null,
            JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
            JsonValue value => value.ToJsonString(),
            _ => throw new InvalidFeatureDefinitionException(
                $"Expected a single value but got '{node.ToJsonString()}'.")
        };
    }
}
