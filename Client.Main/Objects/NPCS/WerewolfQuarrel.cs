using Client.Main.Content;
using Client.Main.Controls.UI;
using Client.Main.Core.Client;
using Client.Main.Networking;
using MUnique.OpenMU.Network.Packets;
using System.Threading.Tasks;

namespace Client.Main.Objects.NPCS
{
    [NpcInfo(407, "Werewolf Quarrel")]
    public class WerewolfQuarrel : NPCObject
    {
        private const long EntranceFee = 3_000_000;

        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"NPC/Npc_Quarrel.bmd");
            await base.Load();
        }
        protected override void HandleClick()
        {
            var svc = MuGame.Network?.GetCharacterService();
            var state = MuGame.Network?.GetCharacterState();
            if (svc == null)
            {
                return;
            }

            if (state == null)
            {
                RequestDialog.ShowInfo("Character state is not available.");
                return;
            }

            // The server lets in during Devin's quest parts 2 and 3 (quest index 5 and 6) and, on this personal
            // server, after the quest for the third class, so that the Flame of Condor can still be found there.
            bool isOnQuest = state.GetLegacyQuestState(5) == LegacyQuestState.Active
                || state.GetLegacyQuestState(6) == LegacyQuestState.Active;
            if (!isOnQuest && !state.IsMasterClass)
            {
                RequestDialog.ShowInfo("You are not on the Barracks of Balgass quest step.");
                return;
            }

            if (state.InventoryZen < EntranceFee)
            {
                RequestDialog.ShowInfo("3,000,000 Zen is required.");
                return;
            }

            RequestDialog.Show(
                "Enter Barracks of Balgass for 3,000,000 Zen?",
                onAccept: () => _ = svc.SendEnterOnWerewolfRequestAsync(),
                onReject: () => { },
                acceptText: "Enter",
                rejectText: "Cancel");
        }
    }
}
