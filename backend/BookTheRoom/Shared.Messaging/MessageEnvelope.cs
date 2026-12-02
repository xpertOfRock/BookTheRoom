using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shared.Messaging
{
    /// <summary>
    /// A delivered message. MessageId is the deduplication key. Sequence grows with every change of
    /// the same order, so a consumer can ignore an older event that arrived late.
    /// </summary>
    public sealed record MessageEnvelope(Guid MessageId, long Sequence, string Type, DateTimeOffset OccurredAt, string Payload);

    /// <summary>One JSON format for everything that goes through the outbox and the broker.</summary>
    public static class MessageJson
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

        public static T Deserialize<T>(string json) where T : class =>
            JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException($"Empty {typeof(T).Name}.");
    }
}
