namespace Citadels.Shared.Protocol;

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