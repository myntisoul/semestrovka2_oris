using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Citadels.Server.Models
{
    public class GameEngine
    {
        internal const int RequiredPlayerCount = 4;

        public GameState State { get; private set; } = new();

        public void Start(List<Player> players)
        {
            if (State.Phase != GamePhase.Lobby)
            {
                throw new InvalidOperationException("Игра уже началась");
            }
            if (players.Count != RequiredPlayerCount)
            {
                throw new InvalidOperationException($"Для начала игры нужно {RequiredPlayerCount} игрока");
            }

            var state = new GameState { Players = players.ToList(), Round = 1 };
            foreach (var player in state.Players)
            {
                player.Gold = 2;
                player.Hand.Clear();
                player.City.Clear();
                for (int i = 0; i < 4; i++)
                {
                    player.Hand.Add(state.Deck.Draw());
                }
            }

            state.CrownedPlayerId = state.Players[Random.Shared.Next(state.Players.Count)].Id;
            State = state;
            BeginCharacterSelection();
        }
        public void BeginCharacterSelection()
        {
            State.Phase = GamePhase.CharacterSelection;
            foreach (var player in State.Players)
            {
                player.Character = null;
                player.BuiltThisTurn = 0;
                player.HasTakenResources = false;
                player.HasUsedAbility = false;
            }

            var characters = Enum.GetValues<CharacterType>();
            Random.Shared.Shuffle(characters);
            State.AvailableCharacters = characters.ToList();

            State.AvailableCharacters.RemoveAt(0);
            var discarded = State.AvailableCharacters.Where(c => c != CharacterType.King).Take(2).ToList();
            foreach (var character in discarded) { State.AvailableCharacters.Remove(character); }

            State.CurrentPlayerId = State.CrownedPlayerId;
        }

        public void SelectCharacter(Guid playerId, CharacterType character)
        {
            if (State.Phase != GamePhase.CharacterSelection)
                throw new InvalidOperationException("Сейчас нельзя выбрать персонажа");
            if (State.CurrentPlayerId != playerId)
                throw new InvalidOperationException("Сейчас выбирает другой игрок");
            if (!State.AvailableCharacters.Contains(character))
                throw new InvalidOperationException("Этот персонаж недоступен");

            var player = State.Players.First(p => p.Id == playerId);
            player.Character = character;
            State.AvailableCharacters.Remove(character);

            if (State.Players.All(p => p.Character != null)) BeginTurns();
            else
            {
                int nextIndex = (State.Players.IndexOf(player) + 1) % State.Players.Count;
                State.CurrentPlayerId = State.Players[nextIndex].Id;
            }
        }

        public void BeginTurns()
        {
            State.AvailableCharacters.Clear();
            State.Phase = GamePhase.PlayerTurn;

            var firstPlayer = State.Players.OrderBy(p => p.Character).First();
            State.CurrentPlayerId = firstPlayer.Id;
        }

        public void Reset() { State = new GameState(); }
    }
}
