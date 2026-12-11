using Citadels.Shared.DTOs;

namespace Citadels.Server.Models;

public record District(int Id, string Name, int Cost, DistrictType Type, string Image = "")
{
    internal DistrictDto ToDto(int? cost = null) => new(Id, Name, cost ?? Cost, Type switch
    {
        DistrictType.Noble => "Дворянский",
        DistrictType.Religious => "Церковный",
        DistrictType.Trade => "Торговый",
        DistrictType.Military => "Воинский",
        DistrictType.Unique => "Бонусный",
        _ => throw new ArgumentOutOfRangeException(nameof(Type))
    }, Image);
}
