using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Citadels.Server.Models
{
    public class Player
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Nickname { get; set; } = "";
        public string Email { get; set; } = "";
        public int Gold { get; set; } = 2;
        public CharacterType? Character {  get; set; }
        public List<District> Hand { get; set; } = new();
        public List<District> City { get; set; } = new();
        public bool HasTakenResources { get; set; }
        public bool HasUsedAbility { get; set; }
        public int BuiltThisTurn { get; set; }
    }
}
