using System.Text.Json;
using System.Text.Json.Serialization;
using Citadels.Shared.DTOs;

namespace Citadels.Shared.Protocol;

public static class MessageSerializer
{
    public static byte[] Serialize(Message message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, GameJsonContext.Default.Message);

    public static Message Deserialize(byte[] data) =>
        JsonSerializer.Deserialize(data, GameJsonContext.Default.Message)
        ?? throw new JsonException("Сообщение отсутствует");
}

[JsonSerializable(typeof(Message))]
[JsonSerializable(typeof(EmptyDto))]
[JsonSerializable(typeof(JoinGameDto))]
[JsonSerializable(typeof(PlayerListDto))]
[JsonSerializable(typeof(SelectedCharacterDto))]
[JsonSerializable(typeof(SelectDistrictDto))]
[JsonSerializable(typeof(BuildDistrictDto))]
[JsonSerializable(typeof(UseAbilityDto))]
[JsonSerializable(typeof(GameStateDto))]
[JsonSerializable(typeof(GameOverDto))]
[JsonSerializable(typeof(ErrorDto))]
internal partial class GameJsonContext : JsonSerializerContext { }
