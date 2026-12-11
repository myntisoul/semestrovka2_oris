using Citadels.Shared.DTOs;

namespace Citadels.Server.Models;

public class GameState
{
    public Guid MatchId { get; } = Guid.NewGuid();
    public List<Player> Players { get; init; } = new();
    public int Round { get; set; }
    public GamePhase Phase { get; set; }
    public Deck Deck { get; } = new();
    public int FirstDraftSeat { get; set; }
    public Guid? CurrentPlayerId { get; set; }
    public List<CharacterType> AvailableCharacters { get; } = new();
    public List<CharacterType> OpenDiscardedCharacters { get; } = new();
    public CharacterType? KilledCharacter { get; set; }
    public CharacterType? RobbedCharacter { get; set; }
    public Guid? ThiefId { get; set; }
    public Guid? FirstCompletedId { get; set; }
    public int TurnNumber { get; set; }
    public int DrawKeepCount { get; set; }
    public string? RoundNotice { get; set; }
    public District? GraveyardOffer { get; set; }
    public Guid? GraveyardOwnerId { get; set; }
    public List<District> DrawOptions { get; } = new();
    public ConstructionDto? LastConstruction { get; set; }
    public GameOverDto? Result { get; set; }
}
