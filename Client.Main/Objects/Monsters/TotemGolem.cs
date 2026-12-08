using Client.Main.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.Main.Objects.Monsters
{
    [NpcInfo(423, "Totem Golem")]
    public class TotemGolem : SoundMonsterObject
    {
        protected override string DeathSoundPath => "Sound/w52/SE_Mon_totemgolem_death01.wav";

        protected override string GetMoveSoundPath() =>
            MuGame.Random.Next(3) < 2
                ? "Sound/w52/SE_Mon_totemgolem_move01.wav"
                : "Sound/w52/SE_Mon_totemgolem_move02.wav";

        protected override string GetAttackSoundPath(int attackType) =>
            attackType == 2
                ? "Sound/w52/SE_Mon_totemgolem_attack02.wav"
                : "Sound/w52/SE_Mon_totemgolem_attack01.wav";

        public TotemGolem()
        {
            // The model is about 1900 units tall (a human monster is about 200), so the default 0.9 made it nine
            // times the height of a character and it covered the whole screen in Elbeland. 0.25 gives about 480:
            // a tree golem two and a half times a character's height, between Kundun and Great Drakan.
            Scale = 0.25f;
        }

        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"Monster/Monster134.bmd");
            await base.Load();
        }
    }
}
