using Citadels.Server.Models;

namespace Citadels.Server.Game;

public class Deck
{
    private readonly List<District> cards = new();

    public int Count => cards.Count;

    public Deck()
    {
        CreateCards();
        Shuffle();
    }

    private void CreateCards()
    {
        int id = 1;

        var templates = new[]
        {
            ("Поместье", 3, DistrictType.Noble),
            ("Замок", 4, DistrictType.Noble),
            ("Дворец", 5, DistrictType.Noble),

            ("Храм", 1, DistrictType.Religious),
            ("Церковь", 2, DistrictType.Religious),
            ("Собор", 5, DistrictType.Religious),

            ("Таверна", 1, DistrictType.Trade),
            ("Рынок", 2, DistrictType.Trade),
            ("Порт", 4, DistrictType.Trade),

            ("Сторожевая башня", 1, DistrictType.Military),
            ("Тюрьма", 2, DistrictType.Military),
            ("Крепость", 5, DistrictType.Military)
        };

        foreach (var template in templates)
        {
            for (int i = 0; i < 5; i++)
            {
                cards.Add(new District
                {
                    Id = id++,
                    Name = template.Item1,
                    Cost = template.Item2,
                    Type = template.Item3
                });
            }
        }
    }

    public void Shuffle()
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);

            (cards[i], cards[j]) =
                (cards[j], cards[i]);
        }
    }

    public District Draw()
    {
        if (cards.Count == 0)
            throw new InvalidOperationException(
                "Колода пуста");

        var card = cards[^1];

        cards.RemoveAt(cards.Count - 1);

        return card;
    }

    public void ReturnToBottom(District card)
    {
        cards.Insert(0, card);
    }
}