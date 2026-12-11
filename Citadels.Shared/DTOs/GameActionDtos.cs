namespace Citadels.Shared.DTOs;

public record BuildDistrictDto(int DistrictId);
public record SelectDistrictDto(int DistrictId);
public record UseAbilityDto(Guid? TargetPlayerId = null, int? DistrictId = null, int? CharacterId = null, string? Mode = null, List<int>? DistrictIds = null);
public record PublicPlayerDto(Guid Id, string Nickname, int Gold, int HandCount,
    string? RevealedCharacter, List<DistrictDto> City, int Score, bool HasCrown = false);
public record PlayerResultDto(Guid Id, string Nickname, int Score, int Districts, int Gold);
public record GameOverDto(Guid WinnerId, string WinnerName, List<PlayerResultDto> Standings);
public record ConstructionDto(Guid PlayerId, string Nickname, int DistrictId, string DistrictName);
public record EmptyDto;

public record AbilityOptionDto(string Label, UseAbilityDto Request);
