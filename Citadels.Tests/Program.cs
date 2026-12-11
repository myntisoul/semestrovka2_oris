using System.Security.Authentication;
using Citadels.Server;
using Citadels.Server.Models;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

CheckDeckAndDraft();
CheckCharacterAbilities();
CheckCityGoalAndScore();
await CheckFullGameOverTlsAsync();
Console.WriteLine("Все проверки пройдены.");

static void CheckDeckAndDraft()
{
    var deck = new Deck();
    var cards = deck.DrawUpTo(100);
    Check(cards.Count == 68 && cards.Select(c => c.Id).Distinct().Count() == 68, "68 уникальных экземпляров карт");
    Check(cards.Count(c => c.Type == DistrictType.Unique) == 14, "14 бонусных кварталов");
    var engine = new GameEngine(); var players = NewPlayers(); engine.Start(players);
    Check(engine.State.AvailableCharacters.Count == 5 && engine.State.OpenDiscardedCharacters.Count == 2 &&
        !engine.State.OpenDiscardedCharacters.Contains(CharacterType.King), "правильный сброс персонажей");
    for (int round = 1; round <= 9; round++)
    {
        DraftRemaining(engine, players);
        while (engine.State.Phase == GamePhase.PlayerTurn)
        {
            var actor = engine.State.CurrentPlayerId!.Value;
            engine.TakeGold(actor); engine.EndTurn(actor);
        }
        Check(engine.State.Phase == GamePhase.CharacterSelection && engine.State.Round == round + 1, "нет искусственного лимита раундов");
    }
}

static (GameEngine Engine, Player[] Players) WithRoles(params CharacterType[] roles)
{
    var engine = new GameEngine(); var players = NewPlayers(); engine.Start(players);
    engine.State.OpenDiscardedCharacters.Clear();
    engine.State.AvailableCharacters.Clear(); engine.State.AvailableCharacters.AddRange(roles);
    DraftRemaining(engine, players);
    return (engine, players);
}

static Player Owner(Player[] players, CharacterType role) => players.Single(p => p.Character == role);

static void CheckCharacterAbilities()
{
    var (engine, players) = WithRoles(CharacterType.Assassin, CharacterType.Thief, CharacterType.King, CharacterType.Merchant);
    var assassin = Owner(players, CharacterType.Assassin); var thief = Owner(players, CharacterType.Thief);
    var king = Owner(players, CharacterType.King); var merchant = Owner(players, CharacterType.Merchant);
    engine.UseAbility(assassin.Id, new(CharacterId: (int)CharacterType.King));
    engine.TakeGold(assassin.Id); engine.EndTurn(assassin.Id);
    Check(engine.State.CurrentPlayerId == thief.Id, "очередность после ассасина");
    engine.UseAbility(thief.Id, new(CharacterId: (int)CharacterType.Merchant));
    int thiefGold = thief.Gold;
    engine.TakeGold(thief.Id); engine.EndTurn(thief.Id);
    Check(engine.State.CurrentPlayerId == merchant.Id && !king.CharacterRevealed, "жертва пропускает ход");
    Check(thief.Gold == thiefGold + 4 && merchant.Gold == 1, "кража до дополнительного золота купца");
    merchant.City.Add(new District(1000, "Рынок", 2, DistrictType.Trade));
    engine.UseAbility(merchant.Id, new(Mode: "income"));
    Check(merchant.Gold == 2, "доход купца");
    engine.TakeGold(merchant.Id); engine.EndTurn(merchant.Id);
    Check(engine.State.CurrentPlayerId == king.Id, "убитый король наследует корону");

    (engine, players) = WithRoles(CharacterType.Magician, CharacterType.Bishop, CharacterType.Architect, CharacterType.Warlord);
    var mage = Owner(players, CharacterType.Magician); var bishop = Owner(players, CharacterType.Bishop);
    var architect = Owner(players, CharacterType.Architect); var warlord = Owner(players, CharacterType.Warlord);
    var mageCards = mage.Hand.Select(d => d.Id).ToArray(); var bishopCards = bishop.Hand.Select(d => d.Id).ToArray();
    engine.UseAbility(mage.Id, new(TargetPlayerId: bishop.Id));
    Check(mage.Hand.Select(d => d.Id).SequenceEqual(bishopCards) && bishop.Hand.Select(d => d.Id).SequenceEqual(mageCards), "обмен рук чародея");
    engine.TakeGold(mage.Id); engine.EndTurn(mage.Id);
    bishop.City.Add(new District(1001, "Храм", 1, DistrictType.Religious));
    engine.UseAbility(bishop.Id, new(Mode: "income")); Check(bishop.Gold == 3, "доход епископа");
    engine.TakeGold(bishop.Id); engine.EndTurn(bishop.Id);
    Check(architect.Hand.Count == 6 && architect.BuildLimit == 3, "зодчий: карты и лимит строительства");
    engine.TakeGold(architect.Id); engine.EndTurn(architect.Id);
    mage.City.Add(new District(1002, "Таверна", 1, DistrictType.Trade));
    Check(!engine.SnapshotFor(warlord).AbilityOptions.Any(o => o.Request.TargetPlayerId == bishop.Id), "защита епископа");
    int gold = warlord.Gold;
    engine.UseAbility(warlord.Id, new(TargetPlayerId: mage.Id, DistrictId: 1002));
    Check(mage.City.Count == 0 && warlord.Gold == gold, "снос квартала за 1 бесплатно");
    Console.WriteLine("Способности классических персонажей.");
}

static void CheckCityGoalAndScore()
{
    var (engine, players) = WithRoles(CharacterType.King, CharacterType.Bishop, CharacterType.Merchant, CharacterType.Warlord);
    var leader = Owner(players, CharacterType.King);
    foreach (var type in Enum.GetValues<DistrictType>()) leader.City.Add(new District(100 + (int)type, type.ToString(), 2, type));
    leader.City.Add(new District(105, "Шестой квартал", 1, DistrictType.Noble));
    var last = new District(106, "Седьмой квартал", 3, DistrictType.Trade);
    leader.Hand.Add(last);
    engine.TakeGold(leader.Id); engine.BuildDistrict(leader.Id, last.Id);
    var state = engine.SnapshotFor(leader);
    Check(state.IsFinalRound && state.Phase == GamePhase.PlayerTurn, "седьмой квартал запускает последний раунд");
    Check(state.Players.Single(p => p.Id == leader.Id).Score == 21, "14 стоимость + 3 цвета + 4 первым");
    engine.EndTurn(leader.Id);
    while (engine.State.Phase == GamePhase.PlayerTurn)
    {
        var later = engine.State.CurrentPlayerId!.Value; engine.TakeGold(later); engine.EndTurn(later);
    }
    Check(engine.State.Round == 1 && engine.State.Result?.WinnerId == leader.Id, "завершение по размеру города");
}

static void DraftRemaining(GameEngine engine, Player[] players)
{
    while (engine.State.Phase == GamePhase.CharacterSelection)
    {
        var current = players.Single(player => player.Id == engine.State.CurrentPlayerId);
        engine.SelectCharacter(current.Id, engine.State.AvailableCharacters[0]);
    }
}

static Player[] NewPlayers() => Enumerable.Range(1, GameRules.PlayerCount)
    .Select(i => new Player { Nickname = $"Player {i}" }).ToArray();

static async Task CheckFullGameOverTlsAsync()
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
    var token = deadline.Token;
    var server = new ServerObject(0, publishLocalFingerprint: false);
    var running = server.ListenAsync(token);
    var peers = new List<GameConnection>();
    try
    {
        try
        {
            using var unexpected = await GameConnection.ConnectAsync(
                "127.0.0.1", server.Port, new string('0', 64), token);
            throw new InvalidOperationException("Сертификат с неверным отпечатком был принят");
        }
        catch (AuthenticationException)
        {
        }

        async Task<GameConnection> Join(string nickname)
        {
            var peer = await GameConnection.ConnectAsync("127.0.0.1", server.Port, server.Fingerprint, token);
            await Send(peer, Message.Create(MessageType.JoinGame,
                new JoinGameDto { Nickname = nickname, Email = "test@example.test" }), token);
            return peer;
        }

        for (int i = 0; i < GameRules.PlayerCount; i++)
        {
            peers.Add(await Join($"Player {i}"));
            foreach (var peer in peers)
            {
                var roster = (await Read(peer, MessageType.PlayerList, token)).GetPayload<PlayerListDto>()!;
                Check(roster.Players.Count == peers.Count, "синхронный список лобби");
            }

            if (i == 0)
            {
                await Send(peers[0], Message.Create(MessageType.StartGame), token);
                await Read(peers[0], MessageType.Error, token);
                using var duplicate = await Join("player 0");
                await Read(duplicate, MessageType.Error, token);
            }
        }

        await Send(peers[0], Message.Create(MessageType.StartGame), token);
        var states = await ReceiveStates(peers, token);
        Guid firstMatch = states[0].MatchId;
        Check(states.All(s => s.Round == 1 && s.Gold == 2 && s.Hand.Count == 4), "начальные ресурсы");
        Check(states.SelectMany(s => s.Hand).Select(card => card.Id).Distinct().Count() == 16, "уникальные карты при раздаче");

        bool checkedDraw = false;
        int built = 0;
        for (int steps = 0; states[0].Phase != GamePhase.Finished && steps < 1000; steps++)
        {
            int active = Array.FindIndex(states, s => s.YourId == s.CurrentPlayerId);
            Check(active >= 0, "определён активный игрок");
            var snapshot = states[active];
            var peer = peers[active];
            if (snapshot.Phase == GamePhase.CharacterSelection)
            {
                Check(states.Where((_, i) => i != active).All(s => s.AvailableCharacters.Count == 0),
                    "роли видны только выбирающему");
                await Send(peer, Message.Create(MessageType.SelectCharacter,
                    new SelectedCharacterDto(snapshot.AvailableCharacters[0].Id)), token);
                states = await ReceiveStates(peers, token);
                continue;
            }

            if (!checkedDraw)
            {
                var outsider = peers[(active + 1) % peers.Count];
                await Send(outsider, Message.Create(MessageType.TakeGold), token);
                await Read(outsider, MessageType.Error, token);
                await Send(peer, Message.Create(MessageType.EndTurn), token);
                await Read(peer, MessageType.Error, token);
                await Send(peer, Message.Create(MessageType.DrawCards), token);
                states = await ReceiveStates(peers, token);
                Check(states[active].DrawOptions.Count == 2 &&
                    states.Where((_, i) => i != active).All(s => s.DrawOptions.Count == 0),
                    "предложенные карты закрыты от соперников");
                await Send(peer, Message.Create(MessageType.SelectDistrict, new SelectDistrictDto(int.MaxValue)), token);
                await Read(peer, MessageType.Error, token);
                int kept = states[active].DrawOptions[0].Id;
                await Send(peer, Message.Create(MessageType.SelectDistrict, new SelectDistrictDto(kept)), token);
                states = await ReceiveStates(peers, token);
                Check(states[active].Hand.Count == snapshot.Hand.Count + 1 &&
                    states[active].Hand.Any(d => d.Id == kept) && states[active].Gold == snapshot.Gold,
                    "выбранная карта перешла в руку");
                checkedDraw = true;
            }
            else if (!snapshot.Hand.Any(d => !snapshot.Players.Single(p => p.Id == snapshot.YourId).City.Any(c => c.Name == d.Name)) && snapshot.CanDrawCards)
            {
                await Send(peer, Message.Create(MessageType.DrawCards), token);
                states = await ReceiveStates(peers, token);
                while (states[active].DrawOptions.Count > 0)
                {
                    var city = states[active].Players.Single(p => p.Id == snapshot.YourId).City;
                    var choice = states[active].DrawOptions.FirstOrDefault(d => !city.Any(c => c.Name == d.Name)) ?? states[active].DrawOptions[0];
                    await Send(peer, Message.Create(MessageType.SelectDistrict, new SelectDistrictDto(choice.Id)), token);
                    states = await ReceiveStates(peers, token);
                }
            }
            else
            {
                await Send(peer, Message.Create(MessageType.TakeGold), token);
                states = await ReceiveStates(peers, token);
                Check(states[active].Gold == snapshot.Gold + 2, "начислены монеты");
            }

            if (states[active].BuildOptions.FirstOrDefault() is { } build)
            {
                int before = states[active].Gold;
                await Send(peer, Message.Create(MessageType.BuildDistrict, new BuildDistrictDto(build.Id)), token);
                states = await ReceiveStates(peers, token);
                Check(states[active].Gold == before - build.Cost &&
                    states[active].Hand.All(d => d.Id != build.Id) &&
                    states.All(s => s.LastConstruction?.DistrictId == build.Id &&
                        s.Players.Single(p => p.Id == snapshot.YourId).City.Any(d => d.Id == build.Id)),
                    "стоимость и постройка синхронизированы");
                built++;
            }

            await Send(peer, Message.Create(MessageType.EndTurn), token);
            states = await ReceiveStates(peers, token);
        }

        Check(built > 0 && checkedDraw && states.All(s => s.Phase == GamePhase.Finished), "матч завершился");
        var expectedScores = states[0].Players.ToDictionary(p => p.Id, p => p.Score);
        var ranks = new[] { "Ассасин", "Вор", "Чародей", "Король", "Епископ", "Купец", "Зодчий", "Кондотьер" };
        var expectedWinner = states[0].Players.OrderByDescending(p => expectedScores[p.Id])
            .ThenByDescending(p => Array.IndexOf(ranks, p.RevealedCharacter)).First().Id;
        foreach (var peer in peers)
        {
            var result = (await Read(peer, MessageType.GameOver, token)).GetPayload<GameOverDto>()!;
            Check(result.Standings.Count == peers.Count && result.WinnerId == expectedWinner &&
                result.Standings.All(p => p.Score == expectedScores[p.Id]),
                "все клиенты получили одинаковые итоги");
        }

        await Send(peers[0], Message.Create(MessageType.StartGame), token);
        states = await ReceiveStates(peers, token);
        Check(states.All(s => s.MatchId != firstMatch && s.Round == 1 && s.Gold == 2 &&
            s.Players.All(p => p.City.Count == 0)), "новая партия сбрасывает города");

        peers[^1].Dispose();
        peers.RemoveAt(peers.Count - 1);
        foreach (var peer in peers)
        {
            var lobby = (await Read(peer, MessageType.PlayerList, token)).GetPayload<PlayerListDto>()!;
            Check(lobby.Players.Count == 3, "отключение возвращает в лобби");
            await Read(peer, MessageType.Error, token);
        }

        peers.Add(await Join("Player 4"));
        foreach (var peer in peers)
            await Read(peer, MessageType.PlayerList, token);
        await Send(peers[0], Message.Create(MessageType.StartGame), token);
        Check((await ReceiveStates(peers, token)).All(s => s.Phase == GamePhase.CharacterSelection),
            "партия запускается после замены игрока");

        Console.WriteLine($"TLS, четыре клиента, {built} построек, победитель, реванш и возврат в лобби.");
    }
    finally
    {
        foreach (var peer in peers)
            peer.Dispose();
        await deadline.CancelAsync();
        await running;
    }
}

static async Task<GameStateDto[]> ReceiveStates(List<GameConnection> peers, CancellationToken token) =>
    await Task.WhenAll(peers.Select(async peer =>
        (await Read(peer, MessageType.GameState, token)).GetPayload<GameStateDto>()!));

static Task Send(GameConnection peer, Message message, CancellationToken token) =>
    peer.Transport.SendAsync(message, token);

static async Task<Message> Read(GameConnection peer, MessageType expected, CancellationToken token)
{
    var received = await peer.Transport.ReceiveAsync(token);
    Check(received?.Type == expected, $"ожидалось {expected}, получено {received?.Type}");
    return received!;
}

static void Check(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException($"Проверка не пройдена: {description}");
}
