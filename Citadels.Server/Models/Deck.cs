namespace Citadels.Server.Models;

public class Deck
{
    private readonly List<District> cards = new();
    public int Count => cards.Count;

    public Deck()
    {
        // Названия и цены сверены с приложенными изображениями. Тиражи карт
        // не указаны в PDF; используем 54 обычные и 14 бонусных карт.
        var templates = new (string Name, int Cost, DistrictType Type, string Image, int Copies)[]
        {
            ("Поместье",3,DistrictType.Noble,"manor",5), ("Замок",4,DistrictType.Noble,"castle",4), ("Дворец",5,DistrictType.Noble,"palace",3),
            ("Храм",1,DistrictType.Religious,"temple",3), ("Церковь",2,DistrictType.Religious,"church",3), ("Монастырь",3,DistrictType.Religious,"monastery",3), ("Собор",5,DistrictType.Religious,"cathedral",2),
            ("Таверна",1,DistrictType.Trade,"tavern",5), ("Рынок",2,DistrictType.Trade,"market",4), ("Торговая точка",2,DistrictType.Trade,"trading_post",3), ("Доки",3,DistrictType.Trade,"docks",3), ("Порт",4,DistrictType.Trade,"port",3), ("Муниципалитет",5,DistrictType.Trade,"town_hall",2),
            ("Сторожевая вышка",1,DistrictType.Military,"watchtower",3), ("Тюрьма",2,DistrictType.Military,"prison",3), ("Марсово поле",3,DistrictType.Military,"battlefield",3), ("Крепость",5,DistrictType.Military,"fortress",2),
            ("Ворота дракона",6,DistrictType.Unique,"dragon_gate",1), ("Кладбище",5,DistrictType.Unique,"graveyard",1), ("Великая стена",6,DistrictType.Unique,"great_wall",1), ("Квартал призраков",2,DistrictType.Unique,"haunted_quarter",2), ("Башня",3,DistrictType.Unique,"keep",3), ("Лаборатория",5,DistrictType.Unique,"laboratory",1), ("Библиотека",6,DistrictType.Unique,"library",1), ("Обсерватория",5,DistrictType.Unique,"observatory",1), ("Школа магии",6,DistrictType.Unique,"school_of_magic",1), ("Кузница",5,DistrictType.Unique,"smithy",1), ("Университет",6,DistrictType.Unique,"university",1)
        };
        var stock = templates.SelectMany(t => Enumerable.Repeat(t, t.Copies))
            .Select((t, i) => new District(i + 1, t.Name, t.Cost, t.Type, "district_" + t.Image + ".png")).ToArray();
        Random.Shared.Shuffle(stock);
        cards.AddRange(stock);
    }

    public District Draw()
    {
        if (cards.Count == 0) throw new InvalidOperationException("Колода пуста");
        var card = cards[^1]; cards.RemoveAt(cards.Count - 1); return card;
    }
    public List<District> DrawUpTo(int count)
    {
        var drawn = new List<District>();
        while (drawn.Count < count && cards.Count > 0) drawn.Add(Draw());
        return drawn;
    }
    public void ReturnToBottom(District card) => cards.Insert(0, card);
}
