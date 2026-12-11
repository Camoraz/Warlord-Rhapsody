using System.Collections.Generic;
using System.Linq;

namespace WarlordRhapsody.Contracts
{
    /// <summary>
    /// The game modes the lobby can offer.
    /// Consumers receive <see cref="All"/> (or any dictionary, e.g. in tests) rather
    /// than reading this class directly.
    /// </summary>
    public static class GameModes
    {
        // Placeholder values.
        public static readonly ModeDescriptor Duel = new ModeDescriptor(
            new ModeId("duel"), "Duel", minPlayers: 2, maxPlayers: 2, minTeams: 2, allowsCustomTeams: false);

        public static readonly ModeDescriptor Skirmish = new ModeDescriptor(
            new ModeId("skirmish"), "Skirmish", minPlayers: 2, maxPlayers: 8, minTeams: 2, allowsCustomTeams: true);

        public static readonly IReadOnlyDictionary<ModeId, ModeDescriptor> All =
            new[] { Duel, Skirmish }.ToDictionary(m => m.Id);
    }
}