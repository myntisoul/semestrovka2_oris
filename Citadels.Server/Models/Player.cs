namespace Citadels.Server.Models;

public class Player
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Nickname { get; init; } = "";
    public string Email { get; init; } = "";
    public int Gold { get; set; }
    public CharacterType? Character { get; set; }
    public List<District> Hand { get; } = new();
    public List<District> City { get; } = new();
    public bool HasTakenResources { get; set; }
    public bool HasUsedAbility { get; set; }
    public bool CharacterRevealed { get; set; }
    public int BuildLimit { get; set; }
    public int BuiltThisTurn { get; set; }
    public bool HasUsedIncome { get; set; }
    public bool UsedLaboratory { get; set; }
    public bool UsedSmithy { get; set; }
    public int HauntedBuiltTurn { get; set; } = -1;
}
