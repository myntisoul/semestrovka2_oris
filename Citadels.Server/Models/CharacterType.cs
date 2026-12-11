using Citadels.Shared.DTOs;

namespace Citadels.Server.Models;

public enum CharacterType
{
    Assassin = 1, Thief, Magician, King, Bishop, Merchant, Architect, Warlord
}

internal static class Guilds
{
    private static readonly Dictionary<CharacterType, CharacterDto> Roles = new()
    {
        [CharacterType.Assassin] = new(1, "Ассасин", "Назовите другого персонажа: он пропустит ход.", AbilityTarget.Character, "role_assassin.png"),
        [CharacterType.Thief] = new(2, "Вор", "Назовите персонажа, кроме ассасина и его жертвы. При раскрытии цели заберите её золото.", AbilityTarget.Character, "role_thief.png"),
        [CharacterType.Magician] = new(3, "Чародей", "Обменяйте всю руку с соперником или выбранные карты с колодой.", AbilityTarget.Magician, "role_magician.png"),
        [CharacterType.King] = new(4, "Король", "Получите корону. Один раз за ход можете получить золото за каждый дворянский квартал.", AbilityTarget.None, "role_king.png"),
        [CharacterType.Bishop] = new(5, "Епископ", "Получите золото за каждый церковный квартал. Кондотьер не может разрушать ваш город, если вы не убиты.", AbilityTarget.None, "role_bishop.png"),
        [CharacterType.Merchant] = new(6, "Купец", "Получите дополнительное золото и один раз за ход доход за торговые кварталы.", AbilityTarget.None, "role_trader.png"),
        [CharacterType.Architect] = new(7, "Зодчий", "Получите две дополнительные карты. Можно построить до трёх кварталов за ход.", AbilityTarget.None, "role_architect.png"),
        [CharacterType.Warlord] = new(8, "Кондотьер", "Получите доход за воинские кварталы и можете разрушить один квартал за его стоимость минус один.", AbilityTarget.District, "role_condotier.png")
    };

    public static CharacterDto Describe(CharacterType role) => Roles[role];
}
