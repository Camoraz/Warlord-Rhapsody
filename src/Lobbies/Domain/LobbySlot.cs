using WarlordRhapsody.Contracts;

namespace WarlordRhapsody.Lobbies.Domain
{
    /// <summary>
    /// One seat in a lobby. Has occupier, team, whether they're ready...
    /// </summary>
    public sealed class LobbySlot
    {
        public int Index { get; }
        public AccountId Occupant { get; internal set; }

        /// <summary>When continuing a saved match: the only account allowed to take this slot.</summary>
        public AccountId ReservedFor { get; internal set; }

        public string DisplayName { get; internal set; }
        public int TeamId { get; internal set; }
        public bool Ready { get; internal set; }

        /// <summary>Which bot sits here; null when the occupant is a human (or the slot is empty).</summary>
        public BotId Bot { get; internal set; }

        public bool IsOccupied => Occupant != null;
        public bool IsBot => Bot != null;

        /// <summary>
        /// Clears readiness, the way every "the table changed, confirm again" rule does. A bot has
        /// nobody to confirm, so it stays ready: no reset can ever leave a bot blocking the start.
        /// </summary>
        internal void ResetReady() => Ready = IsBot;

        internal LobbySlot(int index)
        {
            Index = index;
            TeamId = index; // free-for-all by default: everyone on their own team
        }
    }
}
