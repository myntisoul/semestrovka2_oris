using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Citadels.Shared.DTOs
{
    public record DistrictDto(int Id, string Name, int Cost, string Type);
    public record CharacterDto(int Id, string Name);

}
