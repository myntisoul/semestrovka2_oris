using Citadels.Server.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Citadels.Server.Models
{
    public class GameState
    {
        public List<Player> Players { get; init; } = new();
        public int Round {  get; set; }
        public GamePhase Phase { get; set; } = GamePhase.Lobby;
        public Deck Deck { get; } = new();
        public Guid? CrownedPlayerId { get; set; }
        public Guid? CurrentPlayerId { get; set; }  
        public List<CharacterType> AvailableCharacters { get; set; } = new();
    }
}
