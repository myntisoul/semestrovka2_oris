using Citadels.Shared.DTOs;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Citadels.Shared.Protocol;

public class Message
{
    public required MessageType Type { get; set; }
    public required JsonElement Payload { get; set; }

    public static Message Create(MessageType type) => Create(type, new EmptyDto());

    public static Message Create<T>(MessageType type, T payload) => new()
    {
        Type = type,
        Payload = JsonSerializer.SerializeToElement(payload, PayloadType<T>())
    };

    public T? GetPayload<T>() => Payload.Deserialize(PayloadType<T>());

    private static JsonTypeInfo<T> PayloadType<T>() =>
        (JsonTypeInfo<T>?)GameJsonContext.Default.GetTypeInfo(typeof(T))
        ?? throw new InvalidOperationException($"Тип {typeof(T).Name} не зарегистрирован в протоколе");
}
