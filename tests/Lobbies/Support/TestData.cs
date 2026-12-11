using System.Collections.Generic;
using System.Linq;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Tests
{
    public static class Accounts
    {
        public static readonly AccountId Alice = new AccountId("alice");
        public static readonly AccountId Bob = new AccountId("bob");
        public static readonly AccountId Cara = new AccountId("cara");
        public static readonly AccountId Dan = new AccountId("dan");
        public static readonly AccountId Eve = new AccountId("eve");
    }

    /// <summary>
    /// Modes used by the tests. Deliberately independent from <see cref="GameModes"/> so changing the
    /// real game balance never breaks a lobby test.
    /// </summary>
    public static class TestModes
    {
        /// <summary>Exactly 2 players, 2 teams, team layout fixed.</summary>
        public static readonly ModeDescriptor Duel = new ModeDescriptor(
            new ModeId("duel"), "Duel", minPlayers: 2, maxPlayers: 2, minTeams: 2, allowsCustomTeams: false);

        /// <summary>2-4 players, at least 2 teams, players choose teams.</summary>
        public static readonly ModeDescriptor Skirmish = new ModeDescriptor(
            new ModeId("skirmish"), "Skirmish", minPlayers: 2, maxPlayers: 4, minTeams: 2, allowsCustomTeams: true);

        /// <summary>1-4 players, one team is enough.</summary>
        public static readonly ModeDescriptor Coop = new ModeDescriptor(
            new ModeId("coop"), "Coop", minPlayers: 1, maxPlayers: 4, minTeams: 1, allowsCustomTeams: true);

        public static readonly IReadOnlyDictionary<ModeId, ModeDescriptor> All =
            new[] { Duel, Skirmish, Coop }.ToDictionary(m => m.Id);

        public static readonly MapId Map = new MapId("test-map");

        public static LobbySettings SettingsFor(ModeDescriptor mode, int? maxPlayers = null, int turnTimer = 0) =>
            new LobbySettings(mode.Id, Map, maxPlayers ?? mode.MaxPlayers, turnTimer);
    }

    /// <summary>Bots used by the tests, independent from <see cref="GameBots"/>.</summary>
    public static class TestBots
    {
        public static readonly BotDescriptor Passive = new BotDescriptor(new BotId("passive"), "Passive bot");
        public static readonly BotDescriptor Other = new BotDescriptor(new BotId("other"), "Other bot");

        public static readonly IReadOnlyDictionary<BotId, BotDescriptor> All =
            new[] { Passive, Other }.ToDictionary(b => b.Id);

        public static readonly AccountId Bot1 = new AccountId("bot:test-1");
        public static readonly AccountId Bot2 = new AccountId("bot:test-2");
        public static readonly AccountId Bot3 = new AccountId("bot:test-3");
    }

    public static class TestSaved
    {
        /// <summary>A saved 2-player match: Alice (player 1, team 0) vs Bob (player 2, team 1).</summary>
        public static SavedMatchInfo AliceVsBob(MatchId id = null) => new SavedMatchInfo(
            id ?? MatchId.New(), TestModes.Duel.Id, TestModes.Map,
            new[]
            {
                new SeatAssignment(Accounts.Alice, 1, 0, "Alice"),
                new SeatAssignment(Accounts.Bob, 2, 1, "Bob"),
            });

        /// <summary>A saved 2-player match: Alice (player 1, team 0) vs a bot (player 2, team 1).</summary>
        public static SavedMatchInfo AliceVsBot(MatchId id = null) => new SavedMatchInfo(
            id ?? MatchId.New(), TestModes.Duel.Id, TestModes.Map,
            new[]
            {
                new SeatAssignment(Accounts.Alice, 1, 0, "Alice"),
                new SeatAssignment(TestBots.Bot1, 2, 1, "Passive bot", TestBots.Passive.Id),
            });
    }
}
