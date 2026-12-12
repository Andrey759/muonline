namespace Client.Main.Models
{
    public struct MoveCommandInfo
    {
        public int Index;
        public string ServerMapName;
        public string DisplayName;
        public int RequiredLevel;
        public int RequiredZen;
        public int RequiredMasterLevel;
        public uint RequiredResets;
        public bool CanMove;
        public bool IsSelected;
        public bool IsStrifeMap;
        public bool IsEventMap;

        /// <summary>The map of the warp target, as sent by the server (0 when the list comes from the data files).</summary>
        public int MapNumber;

        /// <summary>Position in the warp list: the index, or (server list) the first index of its map, so that the
        /// warps of one map stay together.</summary>
        public double SortKey;
    }
}
