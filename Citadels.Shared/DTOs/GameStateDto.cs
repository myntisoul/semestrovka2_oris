namespace Citadels.Shared.DTOs;

public class GameStateDto
{
    public int Round { get; set; }

    public string Phase { get; set; } = "";

    public Guid YourId { get; set; }

    public Guid? CurrentPlayerId { get; set; }

    public int Gold { get; set; }

    public string? Character { get; set; }

    public List<DistrictDto> Hand { get; set; } = new();

    public List<CharacterDto> AvailableCharacters
    { get; set; } = new();
}