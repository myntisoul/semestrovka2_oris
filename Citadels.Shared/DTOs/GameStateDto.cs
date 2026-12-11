namespace Citadels.Shared.DTOs;

public class GameStateDto
{
    public Guid MatchId { get; set; }
    public int Round { get; set; }
    public GamePhase Phase { get; set; }
    public Guid YourId { get; set; }
    public Guid? CurrentPlayerId { get; set; }
    public int Gold { get; set; }
    public CharacterDto? Character { get; set; }
    public bool CanTakeGold { get; set; }
    public bool CanDrawCards { get; set; }
    public bool CanUseAbility { get; set; }
    public bool CanEndTurn { get; set; }
    public bool IsFinalRound { get; set; }
    public ConstructionDto? LastConstruction { get; set; }
    public List<DistrictDto> Hand { get; set; } = new();
    public List<DistrictDto> DrawOptions { get; set; } = new();
    public List<DistrictDto> BuildOptions { get; set; } = new();
    public List<CharacterDto> AvailableCharacters { get; set; } = new();
    public List<CharacterDto> OpenDiscardedCharacters { get; set; } = new();
    public List<AbilityOptionDto> AbilityOptions { get; set; } = new();
    public bool CanExchangeWithDeck { get; set; }
    public int DrawKeepCount { get; set; }
    public string? RoundNotice { get; set; }
    public List<PublicPlayerDto> Players { get; set; } = new();
}
