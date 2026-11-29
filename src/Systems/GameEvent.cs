using System;
using System.Collections.Generic;

/// <summary>
/// An immutable fact about a state change, applied to <see cref="GameState"/> exclusively via <see cref="GameEventApplier"/>.
/// Rejected actions are not events; they use <see cref="GameResult.Rejected"/> instead.
/// </summary>
public abstract record GameEvent
{
    public virtual bool IsBlocking => false;
}

public sealed record UnitMovedEvent : GameEvent
{
    public override bool IsBlocking => true;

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

public sealed record UnitSpawnedEvent(
    int PlayerId,
    int UnitId,
    string DefinitionId,
    HexCoord Position) : GameEvent;

public sealed record UnitDamagedEvent(
    int SourceUnitId,
    int TargetUnitId,
    int DamageAmount) : GameEvent;
