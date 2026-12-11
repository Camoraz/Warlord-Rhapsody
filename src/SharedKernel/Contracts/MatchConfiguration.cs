using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace WarlordRhapsody.Contracts
{
    /// <summary>
    /// One seat in a match: which account plays as which in-match player id and team.
    /// PlayerId is the int the gameplay kernel knows; AccountId never crosses into it.
    ///
    /// A bot's seat looks like any other: it has its own synthetic account, so everything keyed by
    /// account (seat lookup, reconnection) works unchanged. <see cref="Bot"/> says which bot plays
    /// it, and is null for a human.
    /// </summary>
    public sealed record SeatAssignment(
        AccountId Account, int PlayerId, int TeamId, string DisplayName, BotId Bot = null)
    {
        public bool IsBot => Bot != null;
    }

    public sealed record MatchConfiguration
    {
        public MatchId MatchId { get; }
        public ModeId ModeId { get; }
        public MapId MapId { get; }
        /// <summary>Seed for anything random at match creation (map generation, spawn order).</summary>
        public int Seed { get; }
        public IReadOnlyList<SeatAssignment> Seats { get; }

        public MatchConfiguration(
            MatchId matchId, ModeId modeId, MapId mapId, int seed, IEnumerable<SeatAssignment> seats)
        {
            if (seats == null) throw new ArgumentNullException(nameof(seats));

            var copy = new List<SeatAssignment>(seats);
            SeatRules.Validate(copy);

            MatchId = matchId ?? throw new ArgumentNullException(nameof(matchId));
            ModeId = modeId ?? throw new ArgumentNullException(nameof(modeId));
            MapId = mapId ?? throw new ArgumentNullException(nameof(mapId));
            Seed = seed;
            Seats = new ReadOnlyCollection<SeatAssignment>(copy);
        }
    }

    /// <summary>
    /// What the lobby needs to know about a saved match to continue it: same mode, map and seats.
    /// Provided by the Matches context (see ISavedMatchCatalog in Lobbies.Application).
    /// </summary>
    public sealed record SavedMatchInfo
    {
        public MatchId MatchId { get; }
        public ModeId ModeId { get; }
        public MapId MapId { get; }
        public IReadOnlyList<SeatAssignment> Seats { get; }

        public SavedMatchInfo(MatchId matchId, ModeId modeId, MapId mapId, IEnumerable<SeatAssignment> seats)
        {
            if (matchId == null) throw new ArgumentNullException(nameof(matchId));
            if (modeId == null) throw new ArgumentNullException(nameof(modeId));
            if (mapId == null) throw new ArgumentNullException(nameof(mapId));
            if (seats == null) throw new ArgumentNullException(nameof(seats));

            var copy = new List<SeatAssignment>(seats);
            SeatRules.Validate(copy);

            MatchId = matchId;
            ModeId = modeId;
            MapId = mapId;
            Seats = new ReadOnlyCollection<SeatAssignment>(copy);
        }
    }

    /// <summary>
    /// The lobby's read model of a game mode: just the constraints it must enforce when seating
    /// players. The rules themselves (victory conditions, setup) live in the Matches context.
    /// </summary>
    public sealed record ModeDescriptor
    {
        public ModeId Id { get; }
        public string DisplayName { get; }
        public int MinPlayers { get; }
        public int MaxPlayers { get; }
        /// <summary>Minimum number of distinct teams required to start (2 for competitive modes).</summary>
        public int MinTeams { get; }
        /// <summary>False for modes whose team layout is fixed (e.g. free-for-all or duel).</summary>
        public bool AllowsCustomTeams { get; }

        public ModeDescriptor(
            ModeId id, string displayName, int minPlayers, int maxPlayers, int minTeams, bool allowsCustomTeams)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            if (minPlayers < 1 || maxPlayers < minPlayers)
                throw new ArgumentException("Player limits must satisfy 1 <= min <= max.");
            if (minTeams < 1)
                throw new ArgumentException("A mode needs at least one team.", nameof(minTeams));

            Id = id;
            DisplayName = displayName ?? id.Value;
            MinPlayers = minPlayers;
            MaxPlayers = maxPlayers;
            MinTeams = minTeams;
            AllowsCustomTeams = allowsCustomTeams;
        }
    }

    internal static class SeatRules
    {
        public static void Validate(IReadOnlyList<SeatAssignment> seats)
        {
            if (seats.Count == 0)
                throw new ArgumentException("A match needs at least one seat.");

            var players = new HashSet<int>();
            var accounts = new HashSet<AccountId>();
            foreach (var seat in seats)
            {
                if (seat == null) throw new ArgumentException("Seat cannot be null.");
                if (!players.Add(seat.PlayerId))
                    throw new ArgumentException($"Duplicate player id {seat.PlayerId}.");
                if (!accounts.Add(seat.Account))
                    throw new ArgumentException($"Account {seat.Account} is seated twice.");
            }
        }
    }
}
