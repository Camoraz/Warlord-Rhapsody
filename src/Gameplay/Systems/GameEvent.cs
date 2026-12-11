
/// <summary>
/// An immutable fact about a state change, applied to <see cref="GameState"/> exclusively via <see cref="GameEventApplier"/>.
/// Rejected actions are not events; they use <see cref="GameResult.Rejected"/> instead.
/// </summary>
using System.Collections.Generic;
using System;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public abstract record GameEvent
    {
        /// <summary>
        /// Whether the animation system waits to finish
        /// the animation before running others on this event.
        /// </summary>
        public virtual bool AnimationIsBlocking => false;
    }

    public sealed record UnitMovedEvent : GameEvent
    {
        public override bool AnimationIsBlocking => true;

        public int UnitId { get; }
        public IReadOnlyList<HexCoord> Path { get; }
        public int StaminaCost { get; }

        public int Steps => Path.Count - 1;
        public HexCoord Destination => Path[Path.Count - 1];

        public UnitMovedEvent(int unitId, IEnumerable<HexCoord> path, int staminaCost)
        {
            UnitId = unitId;
            Path = ReadOnlyCopy.List(path);
            StaminaCost = staminaCost;

            // The path always includes the tile the unit starts on, so Steps and Destination are
            // only meaningful for a non-empty path. MovementSystem rejects empty paths before this.
            if (Path.Count == 0)
                throw new ArgumentException("A move needs at least its start tile.", nameof(path));
        }
    }

    public sealed record TurnEndedEvent : GameEvent
    {
        public int NextPlayerId { get; }
        public int NewTurn { get; }
        public bool EndRound { get; }

        public IReadOnlyList<int> UnitQueue { get; }

        // Stamina the unit at the front of UnitQueue starts its turn with, after recovery.
        public int NextUnitStamina { get; }

        // Moves the unit at the front of UnitQueue starts its turn with (its moveCap).
        public int NextUnitRemainingMoves { get; }

        public TurnEndedEvent(
            int nextPlayerId,
            int newTurn,
            IEnumerable<int> unitQueue,
            bool endRound,
            int nextUnitStamina,
            int nextUnitRemainingMoves)
        {
            NextPlayerId = nextPlayerId;
            NewTurn = newTurn;
            UnitQueue = ReadOnlyCopy.List(unitQueue);
            EndRound = endRound;
            NextUnitStamina = nextUnitStamina;
            NextUnitRemainingMoves = nextUnitRemainingMoves;
        }
    }

    /// <summary>
    /// Self explanatory. :D
    /// </summary>
    public sealed record UnitSpawnedEvent(
        int PlayerId,
        int UnitId,
        string DefinitionId,
        HexCoord Position) : GameEvent;

    /// <summary>
    /// A unit has been damaged.
    /// </summary>
    /// <param name="SourceUnitId">The unit dealing the damage.</param>
    /// <param name="TargetUnitId">The unit receiving the damage.</param>
    /// <param name="DamageAmount">How much true damage is dealt. Mitigation / multipliers are
    /// computed before emitting the event. This is the source of truth of the resolution.</param>
    public sealed record UnitDamagedEvent(
        int SourceUnitId,
        int TargetUnitId,
        int DamageAmount) : GameEvent
    {
        /// <summary>
        /// How much true damage is dealt. Mitigation / multipliers are
        /// computed before emitting the event. This is the source of
        /// truth of the resolution.
        /// </summary>
        public int DamageAmount { get; init; } = DamageAmount;
    }

    /// <summary>
    /// A unit's health reached zero. Always emitted right after the <see cref="UnitDamagedEvent"/> that
    /// caused it. Carries the owner and position because applying it removes the unit from the
    /// state, and presentation still needs them afterwards.
    /// </summary>
    public sealed record UnitDiedEvent(
        int UnitId,
        int OwnerId,
        HexCoord Position,
        int KillerUnitId) : GameEvent;

    /// <summary>
    /// The match is decided. <see cref="WinningTeamId"/> is <see cref="GameState.NeutralTeam"/> for a
    /// draw. It does not change the game state; the match lifecycle (Finished) lives in the Matches context.
    /// </summary>
    public sealed record MatchEndedEvent(int WinningTeamId) : GameEvent
    {
        public bool IsDraw => WinningTeamId == GameState.NeutralTeam;
    }
}
