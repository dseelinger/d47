using System.Text.Json;
using System.Text.Json.Serialization;

namespace D47.Core.Adventures;

/// <summary>Reads and writes a trigger in the shape <c>adventures.json</c> gives one.</summary>
internal sealed class AdventureTriggerConverter : JsonConverter<AdventureTrigger>
{
    public override AdventureTrigger? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (JsonSerializer.Deserialize<AdventureStore.TriggerRecord>(ref reader, options) is not { } record)
        {
            return null;
        }

        return AdventureValidation.TryKind(record.Kind, out var kind)
            ? AdventureStore.FromTrigger(record, kind)
            : throw new JsonException($"\"{record.Kind}\" is not a trigger kind.");
    }

    public override void Write(Utf8JsonWriter writer, AdventureTrigger value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, AdventureStore.ToTrigger(value), options);
}
