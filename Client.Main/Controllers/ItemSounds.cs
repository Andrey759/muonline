namespace Client.Main.Controllers
{
    /// <summary>
    /// Interface sounds of item handling (original client files in Data/Sound): picking up and putting down an item in
    /// the inventory, vault or chaos machine, selling, buying and repairing.
    /// </summary>
    public static class ItemSounds
    {
        public const string Move = "Sound/pGetItem.wav";
        public const string Sell = "Sound/pDropMoney.wav";

        /// <summary>A bought item lands in the inventory, so it sounds like putting an item down.</summary>
        public const string Buy = Move;

        public const string Repair = "Sound/iRepair.wav";

        /// <summary>How long after a repair request a rising durability counts as its answer.</summary>
        private const long RepairAnswerWindowMs = 3000;

        private static long _repairRequestedAt = long.MinValue;

        public static void PlayMove() => SoundController.Instance.PlayBuffer(Move);
        public static void PlaySell() => SoundController.Instance.PlayBuffer(Sell);
        public static void PlayBuy() => SoundController.Instance.PlayBuffer(Buy);

        /// <summary>
        /// Remembers a repair request. OpenMU answers a repair only with the new durability (and Zen),
        /// so the repair sound plays when the durability of an item rises shortly afterwards.
        /// </summary>
        public static void MarkRepairRequested() => System.Threading.Interlocked.Exchange(ref _repairRequestedAt, System.Environment.TickCount64);

        /// <summary>Plays the repair sound once for a repair request (also for "repair all" with several items).</summary>
        public static void OnDurabilityRaised()
        {
            long requestedAt = System.Threading.Interlocked.Exchange(ref _repairRequestedAt, long.MinValue);
            if (requestedAt != long.MinValue && System.Environment.TickCount64 - requestedAt <= RepairAnswerWindowMs)
            {
                MuGame.ScheduleOnMainThread(() => SoundController.Instance.PlayBuffer(Repair));
            }
        }
    }
}
