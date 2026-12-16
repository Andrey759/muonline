using Client.Main.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.Main.Objects.Monsters
{
    public class GuardsmanKnight : MonsterObject
    {
        public GuardsmanKnight()
        {
        }

        public override async Task Load()
        {
            // The model has no textures of its own: it wears the ones of the Blood Castle guard NPC.
            Model = await BMDLoader.Instance.Prepare("Monster/Monster71.bmd", "NPC");
            await base.Load();
        }
    }
}
