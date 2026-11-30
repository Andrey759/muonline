using System;

namespace Client.Main.Controls.UI.Game.Common
{
    /// <summary>
    /// The order of a sort button (inventory, vault tab): the first click puts the most valuable items first,
    /// the next one the cheapest first, and so on. It starts again with the most valuable after five minutes
    /// without sorting and when <see cref="Reset"/> is called (the window is opened or closed, another vault tab).
    /// </summary>
    public sealed class SortOrderToggle
    {
        private static readonly TimeSpan ResetAfter = TimeSpan.FromMinutes(5);

        private bool _cheapestNext;
        private DateTime _lastSortUtc = DateTime.MinValue;

        /// <summary>Whether the next sort puts the cheapest items first.</summary>
        public bool CheapestNext => _cheapestNext && DateTime.UtcNow - _lastSortUtc <= ResetAfter;

        /// <summary>The hint of the button, which tells what the next click does.</summary>
        public string Hint => CheapestNext ? "Sort: cheapest first" : "Sort: most valuable first";

        /// <summary>Takes the order of this sort and switches to the other one for the next sort.</summary>
        /// <returns><c>true</c>, if this sort puts the cheapest items first.</returns>
        public bool Next()
        {
            bool cheapestFirst = CheapestNext;
            _cheapestNext = !cheapestFirst;
            _lastSortUtc = DateTime.UtcNow;
            return cheapestFirst;
        }

        /// <summary>Starts again with the most valuable items first.</summary>
        public void Reset()
        {
            _cheapestNext = false;
            _lastSortUtc = DateTime.MinValue;
        }
    }
}
