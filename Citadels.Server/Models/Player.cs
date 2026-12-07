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
    }
}
