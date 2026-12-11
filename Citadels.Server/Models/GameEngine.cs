using Citadels.Shared.DTOs;

namespace Citadels.Server.Models;

public class GameEngine
{
    private const int StartingGold = 2;
    private const int StartingHandSize = 4;
    private const int GoldIncome = 2;

    public GameState State { get; private set; } = new();

    public void Start(IReadOnlyCollection<Player> players)
    {
        if (State.Phase is not (GamePhase.Lobby or GamePhase.Finished))
            throw new InvalidOperationException("Партия уже идёт");
        if (players.Count != GameRules.PlayerCount)
            throw new InvalidOperationException($"Для начала партии нужно {GameRules.PlayerCount} игрока");

        var state = new GameState
        {
            Players = players.ToList(),
            Round = 1,
            FirstDraftSeat = Random.Shared.Next(players.Count)
        };

        foreach (var player in state.Players)
        {
            player.Gold = StartingGold;
            player.Hand.Clear();
            player.City.Clear();
            player.HauntedBuiltTurn = -1;
            player.Hand.AddRange(state.Deck.DrawUpTo(StartingHandSize));
        }

        State = state;
        BeginDraft();
    }

    private void BeginDraft()
    {
        State.Phase = GamePhase.CharacterSelection;
        var roles = Enum.GetValues<CharacterType>();
        Random.Shared.Shuffle(roles);
        State.AvailableCharacters.Clear();
        State.OpenDiscardedCharacters.Clear();
        State.OpenDiscardedCharacters.AddRange(roles.Where(r => r != CharacterType.King).Take(2));
        State.AvailableCharacters.AddRange(roles.Where(r => !State.OpenDiscardedCharacters.Contains(r)).Skip(1).Order());
        State.KilledCharacter = null;
        State.RobbedCharacter = null;
        State.ThiefId = null;
        State.RoundNotice = null;
        State.DrawOptions.Clear();
        State.DrawKeepCount = 0;
        State.CurrentPlayerId = State.Players[State.FirstDraftSeat].Id;

        foreach (var player in State.Players)
        {
            player.Character = null;
            player.CharacterRevealed = false;
            player.HasTakenResources = false;
            player.HasUsedAbility = false;
            player.BuildLimit = 1;
            player.BuiltThisTurn = 0;
            player.HasUsedIncome = false;
            player.UsedLaboratory = false;
            player.UsedSmithy = false;
        }
    }

    public void SelectCharacter(Guid playerId, CharacterType character)
    {
        if (State.Phase != GamePhase.CharacterSelection)
            throw new InvalidOperationException("Сейчас нельзя выбрать персонажа");

        var player = RequireCurrentPlayer(playerId);
        if (!State.AvailableCharacters.Remove(character))
            throw new InvalidOperationException("Этот персонаж недоступен");

        player.Character = character;
        if (State.Players.All(p => p.Character.HasValue))
        {
            State.AvailableCharacters.Clear();
            State.Phase = GamePhase.PlayerTurn;
            BeginTurn(State.Players.MinBy(p => p.Character)!);
            return;
        }

        int nextSeat = (State.Players.IndexOf(player) + 1) % State.Players.Count;
        State.CurrentPlayerId = State.Players[nextSeat].Id;
    }

    private void BeginTurn(Player player)
    {
        player.CharacterRevealed = true;
        State.CurrentPlayerId = player.Id;
        State.TurnNumber++;
        if (player.Character == CharacterType.King)
            State.FirstDraftSeat = State.Players.IndexOf(player);
        if (player.Character == State.RobbedCharacter && State.ThiefId is { } thiefId)
        {
            var thief = State.Players.Single(p => p.Id == thiefId);
            thief.Gold += player.Gold;
            player.Gold = 0;
        }
        if (player.Character == CharacterType.Merchant) player.Gold++;
        if (player.Character == CharacterType.Architect)
        {
            player.BuildLimit = 3;
            player.Hand.AddRange(State.Deck.DrawUpTo(2));
        }
    }

    public void TakeGold(Guid playerId)
    {
        var player = RequireResourceChoice(playerId);
        player.Gold += GoldIncome;
        player.HasTakenResources = true;
    }

    public void DrawCards(Guid playerId)
    {
        var player = RequireResourceChoice(playerId);
        if (State.Deck.Count == 0)
            throw new InvalidOperationException("Колода пуста. Возьмите монеты");

        State.DrawOptions.AddRange(State.Deck.DrawUpTo(Has(player, "observatory") ? 3 : 2));
        State.DrawKeepCount = Math.Min(State.DrawOptions.Count, Has(player, "library") ? 2 : 1);
    }

    public void SelectDistrict(Guid playerId, int districtId)
    {
        var player = RequireTurn(playerId);
        var chosen = State.DrawOptions.Find(d => d.Id == districtId);
        if (chosen == null)
            throw new InvalidOperationException("Выберите одну из предложенных карт");

        State.DrawOptions.Remove(chosen);
        player.Hand.Add(chosen);
        if (--State.DrawKeepCount == 0)
        {
            foreach (var card in State.DrawOptions) State.Deck.ReturnToBottom(card);
            State.DrawOptions.Clear();
            player.HasTakenResources = true;
        }
    }

    public void BuildDistrict(Guid playerId, int districtId)
    {
        var player = RequireResourcesTaken(playerId);
        if (player.BuiltThisTurn >= player.BuildLimit)
            throw new InvalidOperationException("Лимит строительства в этом ходу исчерпан");

        var district = RequireCardInHand(player, districtId);
        if (player.City.Any(d => d.Name == district.Name))
            throw new InvalidOperationException("Такой квартал уже построен");
        int cost = district.Cost;
        if (player.Gold < cost)
            throw new InvalidOperationException("Для строительства не хватает монет");

        player.Gold -= cost;
        player.BuiltThisTurn++;
        player.Hand.Remove(district);
        player.City.Add(district);
        if (Is(district, "haunted_quarter")) player.HauntedBuiltTurn = State.TurnNumber;
        if (player.City.Count >= GameRules.CityGoal && State.FirstCompletedId == null)
            State.FirstCompletedId = player.Id;
        State.LastConstruction = new ConstructionDto(player.Id, player.Nickname, district.Id, district.Name);
    }

    public void UseAbility(Guid playerId, UseAbilityDto request)
    {
        if (State.GraveyardOffer != null)
        {
            if (State.GraveyardOwnerId != playerId || request.Mode is not ("graveyard" or "declineGraveyard"))
                throw new InvalidOperationException("Ожидается решение владельца кладбища");
            var owner = State.Players.Single(p => p.Id == playerId);
            if (request.Mode == "graveyard")
            {
                if (owner.Gold < 1) throw new InvalidOperationException("Не хватает золота");
                owner.Gold--;
                owner.Hand.Add(State.GraveyardOffer);
            }
            else State.Deck.ReturnToBottom(State.GraveyardOffer);
            State.GraveyardOffer = null;
            State.GraveyardOwnerId = null;
            return;
        }
        var player = RequireTurn(playerId);
        if (State.DrawOptions.Count > 0) throw new InvalidOperationException("Сначала завершите выбор карт");

        if (request.Mode == "laboratory")
        {
            if (!Has(player, "laboratory") || player.UsedLaboratory) throw new InvalidOperationException("Лаборатория недоступна");
            var card = RequireCardInHand(player, request.DistrictId);
            player.Hand.Remove(card); State.Deck.ReturnToBottom(card); player.Gold++; player.UsedLaboratory = true;
            return;
        }
        if (request.Mode == "smithy")
        {
            if (!Has(player, "smithy") || player.UsedSmithy || player.Gold < 2 || State.Deck.Count < 3)
                throw new InvalidOperationException("Кузница недоступна");
            player.Gold -= 2; player.Hand.AddRange(State.Deck.DrawUpTo(3)); player.UsedSmithy = true;
            return;
        }
        if (request.Mode == "income" || (request.Mode == null && player.Character is (CharacterType.King or CharacterType.Bishop or CharacterType.Merchant)))
        {
            var type = player.Character switch
            {
                CharacterType.King => DistrictType.Noble, CharacterType.Bishop => DistrictType.Religious,
                CharacterType.Merchant => DistrictType.Trade, CharacterType.Warlord => DistrictType.Military,
                _ => throw new InvalidOperationException("У персонажа нет дохода за кварталы")
            };
            if (player.HasUsedIncome) throw new InvalidOperationException("Доход уже получен");
            player.Gold += player.City.Count(d => d.Type == type || Is(d, "school_of_magic"));
            player.HasUsedIncome = true;
            return;
        }
        if (player.HasUsedAbility) throw new InvalidOperationException("Способность уже использована");
        switch (player.Character)
        {
            case CharacterType.Assassin:
            case CharacterType.Thief:
                if (request.CharacterId is not int rank || rank < 1 || rank > 8)
                    throw new InvalidOperationException("Выберите персонажа");
                var target = (CharacterType)rank;
                if (target == player.Character || State.OpenDiscardedCharacters.Contains(target) ||
                    (player.Character == CharacterType.Thief && (target == CharacterType.Assassin || target == State.KilledCharacter)))
                    throw new InvalidOperationException("Недопустимая цель");
                if (player.Character == CharacterType.Assassin) State.KilledCharacter = target;
                else { State.RobbedCharacter = target; State.ThiefId = player.Id; }
                State.RoundNotice = $"{Guilds.Describe(player.Character.Value).Name}: цель — {Guilds.Describe(target).Name}";
                break;
            case CharacterType.Magician:
                if (request.Mode == "exchangeDeck")
                {
                    var ids = request.DistrictIds ?? new();
                    if (ids.Count == 0 || ids.Distinct().Count() != ids.Count)
                        throw new InvalidOperationException("Выберите карты для обмена");
                    var chosen = ids.Select(id => RequireCardInHand(player, id)).ToList();
                    foreach (var card in chosen) { player.Hand.Remove(card); State.Deck.ReturnToBottom(card); }
                    player.Hand.AddRange(State.Deck.DrawUpTo(chosen.Count));
                }
                else
                {
                    var other = State.Players.Find(p => p.Id == request.TargetPlayerId && p.Id != player.Id)
                        ?? throw new InvalidOperationException("Выберите соперника");
                    var old = player.Hand.ToList(); player.Hand.Clear(); player.Hand.AddRange(other.Hand);
                    other.Hand.Clear(); other.Hand.AddRange(old);
                }
                break;
            case CharacterType.Warlord:
                var victim = State.Players.Find(p => p.Id == request.TargetPlayerId)
                    ?? throw new InvalidOperationException("Выберите город");
                var district = victim.City.Find(d => d.Id == request.DistrictId)
                    ?? throw new InvalidOperationException("Квартал не найден");
                if (!CanDestroy(player, victim, district)) throw new InvalidOperationException("Этот квартал нельзя разрушить");
                player.Gold -= DestroyCost(victim, district);
                victim.City.Remove(district);
                var cemetery = victim != player && Has(victim, "graveyard") && victim.Gold > 0 ? victim : null;
                if (cemetery != null) { State.GraveyardOwnerId = cemetery.Id; State.GraveyardOffer = district; }
                else State.Deck.ReturnToBottom(district);
                State.RoundNotice = $"Кондотьер разрушил «{district.Name}»";
                break;
            default:
                throw new InvalidOperationException("Способность применяется автоматически или недоступна");
        }
        player.HasUsedAbility = true;
    }

    public void EndTurn(Guid playerId)
    {
        RequireResourcesTaken(playerId);
        var next = State.Players.Where(p => !p.CharacterRevealed && p.Character != State.KilledCharacter).MinBy(p => p.Character);
        if (next != null) { BeginTurn(next); return; }
        if (State.KilledCharacter == CharacterType.King)
        {
            var king = State.Players.Find(p => p.Character == CharacterType.King);
            if (king != null) State.FirstDraftSeat = State.Players.IndexOf(king);
        }
        if (IsFinalRound) { Finish(); return; }
        State.Round++;
        BeginDraft();
    }

    private void Finish()
    {
        var standings = State.Players
            .Select(player => new PlayerResultDto(player.Id, player.Nickname, Score(player), player.City.Count, player.Gold))
            .OrderByDescending(result => result.Score)
            .ThenByDescending(result => State.Players.Single(p => p.Id == result.Id).Character)
            .ToList();

        var winner = standings[0];
        State.Result = new GameOverDto(winner.Id, winner.Nickname, standings);
        State.CurrentPlayerId = null;
        State.Phase = GamePhase.Finished;
    }

    public GameStateDto SnapshotFor(Player player)
    {
        bool isCurrentPlayer = State.CurrentPlayerId == player.Id;
        bool canAct = isCurrentPlayer && State.Phase == GamePhase.PlayerTurn && State.GraveyardOffer == null;
        bool canChooseResources = canAct && !player.HasTakenResources && State.DrawOptions.Count == 0;
        bool resourcesTaken = canAct && player.HasTakenResources;
        var abilityOptions = AbilityOptions(player, canAct);
        bool canExchange = canAct && State.DrawOptions.Count == 0 && player.Character == CharacterType.Magician && !player.HasUsedAbility && player.Hand.Count > 0;
        return new GameStateDto
        {
            MatchId = State.MatchId,
            Round = State.Round,
            Phase = State.Phase,
            YourId = player.Id,
            CurrentPlayerId = State.CurrentPlayerId,
            Gold = player.Gold,
            Character = player.Character is { } role ? Guilds.Describe(role) : null,
            CanTakeGold = canChooseResources,
            CanDrawCards = canChooseResources && State.Deck.Count > 0,
            CanEndTurn = resourcesTaken,
            CanUseAbility = abilityOptions.Count > 0 || canExchange,
            AbilityOptions = abilityOptions,
            CanExchangeWithDeck = canExchange,
            OpenDiscardedCharacters = State.OpenDiscardedCharacters.Select(Guilds.Describe).ToList(),
            RoundNotice = State.GraveyardOffer != null ? State.RoundNotice + "; ожидание решения владельца кладбища" : State.RoundNotice,
            DrawKeepCount = canAct ? State.DrawKeepCount : 0,
            IsFinalRound = IsFinalRound,
            LastConstruction = State.LastConstruction,
            AvailableCharacters = isCurrentPlayer && State.Phase == GamePhase.CharacterSelection
                ? State.AvailableCharacters.Select(Guilds.Describe).ToList()
                : new(),
            DrawOptions = canAct ? State.DrawOptions.Select(d => d.ToDto()).ToList() : new(),
            Hand = player.Hand.Select(d => d.ToDto()).ToList(),
            BuildOptions = resourcesTaken && player.BuiltThisTurn < player.BuildLimit
                ? player.Hand.Where(d => d.Cost <= player.Gold && !player.City.Any(c => c.Name == d.Name))
                    .Select(d => d.ToDto()).ToList()
                : new(),
            Players = State.Players.Select(p => new PublicPlayerDto(
                p.Id, p.Nickname, p.Gold, p.Hand.Count,
                p.CharacterRevealed && p.Character is { } revealed ? Guilds.Describe(revealed).Name : null,
                p.City.Select(d => d.ToDto()).ToList(), Score(p), State.Players[State.FirstDraftSeat].Id == p.Id)).ToList()
        };
    }

    private bool IsFinalRound => State.FirstCompletedId != null || State.Players.Any(p => p.City.Count >= GameRules.CityGoal);

    private static bool Is(District d, string key) => d.Image == "district_" + key + ".png";
    private static bool Has(Player p, string key) => p.City.Any(d => Is(d, key));
    private int DestroyCost(Player victim, District d) => d.Cost - 1 + (Has(victim, "great_wall") && !Is(d, "great_wall") ? 1 : 0);
    private bool CanDestroy(Player actor, Player victim, District d) =>
        victim.City.Count < GameRules.CityGoal && !Is(d, "keep") &&
        (victim.Character != CharacterType.Bishop || State.KilledCharacter == CharacterType.Bishop) &&
        actor.Gold >= DestroyCost(victim, d);

    private List<AbilityOptionDto> AbilityOptions(Player p, bool canAct)
    {
        var result = new List<AbilityOptionDto>();
        void Add(string label, UseAbilityDto request) => result.Add(new(label, request));
        if (State.GraveyardOwnerId == p.Id && State.GraveyardOffer is { } offer)
        {
            Add($"Забрать «{offer.Name}» за 1 золото", new(Mode: "graveyard"));
            Add("Отказаться от карты", new(Mode: "declineGraveyard"));
        }
        if (!canAct || State.DrawOptions.Count > 0) return result;
        if (!p.HasUsedIncome && p.Character is (CharacterType.King or CharacterType.Bishop or CharacterType.Merchant or CharacterType.Warlord))
            Add("Получить доход за кварталы", new(Mode: "income"));
        if (!p.HasUsedAbility)
        {
            if (p.Character is CharacterType.Assassin or CharacterType.Thief)
                foreach (var role in Enum.GetValues<CharacterType>().Where(r => r != p.Character && !State.OpenDiscardedCharacters.Contains(r) &&
                    (p.Character != CharacterType.Thief || (r != CharacterType.Assassin && r != State.KilledCharacter))))
                    Add((p.Character == CharacterType.Assassin ? "Убить: " : "Обворовать: ") + Guilds.Describe(role).Name, new(CharacterId: (int)role));
            if (p.Character == CharacterType.Magician)
                foreach (var other in State.Players.Where(o => o != p))
                    Add("Обменять руку: " + other.Nickname, new(TargetPlayerId: other.Id));
            if (p.Character == CharacterType.Warlord)
                foreach (var victim in State.Players)
                    foreach (var district in victim.City.Where(d => CanDestroy(p, victim, d)))
                        Add($"Разрушить: {victim.Nickname} · {district.Name} ({DestroyCost(victim, district)})", new(TargetPlayerId: victim.Id, DistrictId: district.Id));
        }
        if (Has(p, "laboratory") && !p.UsedLaboratory)
            foreach (var district in p.Hand)
                Add("Лаборатория: сбросить «" + district.Name + "»", new(DistrictId: district.Id, Mode: "laboratory"));
        if (Has(p, "smithy") && !p.UsedSmithy && p.Gold >= 2 && State.Deck.Count >= 3)
            Add("Кузница: 3 карты за 2 золота", new(Mode: "smithy"));
        return result;
    }

    private int Score(Player player)
    {
        int types = player.City.Select(d => d.Type).Distinct().Count();
        bool haunted = Has(player, "haunted_quarter") && player.HauntedBuiltTurn != State.TurnNumber && player.City.Count(d => d.Type == DistrictType.Unique) > 1;
        return player.City.Sum(d => d.Cost + (Is(d, "dragon_gate") || Is(d, "university") ? 2 : 0))
            + (types == 5 || (types == 4 && haunted) ? 3 : 0)
            + (player.City.Count >= GameRules.CityGoal ? (State.FirstCompletedId == player.Id ? 4 : 2) : 0);
    }

    private static District RequireCardInHand(Player player, int? districtId) =>
        player.Hand.Find(d => d.Id == districtId)
        ?? throw new InvalidOperationException("Такой карты нет в вашей руке");

    private Player RequireCurrentPlayer(Guid playerId)
    {
        if (State.CurrentPlayerId != playerId)
            throw new InvalidOperationException("Сейчас действует другой игрок");
        return State.Players.First(p => p.Id == playerId);
    }

    private Player RequireTurn(Guid playerId)
    {
        if (State.GraveyardOffer != null) throw new InvalidOperationException("Ожидается решение владельца кладбища");
        if (State.Phase != GamePhase.PlayerTurn)
            throw new InvalidOperationException("Действие доступно во время хода");
        return RequireCurrentPlayer(playerId);
    }

    private Player RequireResourcesTaken(Guid playerId)
    {
        var player = RequireTurn(playerId);
        if (!player.HasTakenResources)
            throw new InvalidOperationException("Сначала возьмите монеты или выберите карту");
        return player;
    }

    private Player RequireResourceChoice(Guid playerId)
    {
        var player = RequireTurn(playerId);
        if (player.HasTakenResources || State.DrawOptions.Count > 0)
            throw new InvalidOperationException("Ресурсы уже выбраны");
        return player;
    }

    public void Reset() => State = new();
}
