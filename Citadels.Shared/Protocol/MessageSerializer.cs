using System.Text.Json;
using System.Text.Json.Serialization;

namespace Citadels.Shared.Protocol;

public static class MessageSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters =
        {
            new JsonStringEnumConverter(allowIntegerValues: false)
        }
    };

    public static byte[] Serialize(Message message)
    {
        return JsonSerializer.SerializeToUtf8Bytes(message, Options);
    }

    public static Message Deserialize(byte[] data)
    {
        return JsonSerializer.Deserialize<Message>(data, Options)
            ?? throw new JsonException("Invalid message");
    }
}