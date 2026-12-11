using System.Text.Json.Serialization;

namespace Citadels.Shared.Protocol;

[JsonConverter(typeof(MessageTypeConverter))]
public enum MessageType
{
    JoinGame,
    PlayerList,
    StartGame,
    SelectCharacter,
    TakeGold,
    DrawCards,
    SelectDistrict,
    BuildDistrict,
    UseAbility,
    EndTurn,
    GameState,
    GameOver,
    Error
}

public sealed class MessageTypeConverter : JsonStringEnumConverter<MessageType>
{
    public MessageTypeConverter() : base(allowIntegerValues: false) { }
}
