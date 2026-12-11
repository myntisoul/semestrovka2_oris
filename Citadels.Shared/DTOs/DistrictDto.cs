namespace Citadels.Shared.DTOs;

public record DistrictDto(int Id, string Name, int Cost, string Type, string Image = "");
public record CharacterDto(int Id, string Name, string Description, AbilityTarget Target = AbilityTarget.None, string Image = "");
