using System.Text.Json.Serialization;

namespace Citadels.Shared.DTOs;

public static class GameRules
{
    public const int PlayerCount = 4;
    public const int CityGoal = 7;
}

[JsonConverter(typeof(JsonStringEnumConverter<GamePhase>))]
public enum GamePhase
{
    Lobby, CharacterSelection, PlayerTurn, Finished
}

[JsonConverter(typeof(JsonStringEnumConverter<AbilityTarget>))]
public enum AbilityTarget
{
    None, Character, Magician, District
}
