using System.Collections.Generic;

/// <summary>
/// A player's intent. Actions are immutable messages: executing one only decides what would
/// happen (a <see cref="GameResult"/>); it never mutates the <see cref="GameState"/>.
/// </summary>
public abstract record GameAction(int PlayerId)
{
    public abstract GameResult Execute(GameState state);
}

public abstract record UnitAction(int PlayerId, int UnitId) : GameAction(PlayerId);

public sealed record MoveUnitAction : UnitAction
{
    public IReadOnlyList<HexCoord> Path { get; }

    public MoveUnitAction(int playerId, int unitId, IEnumerable<HexCoord> path)
        : base(playerId, unitId)
    {
        Path = ReadOnlyCopy.List(path);
    }

    public override GameResult Execute(GameState state)
    {
        return MovementSystem.MoveUnit(state, this);
    }
}

public sealed record EndTurnAction(int PlayerId) : GameAction(PlayerId)
{
    public override GameResult Execute(GameState state)
    {
        return TurnSystem.EndTurn(state, this);
    }
}

public sealed record SpawnUnitAction(int PlayerId, string DefinitionId, HexCoord Position) : GameAction(PlayerId)
{
    public override GameResult Execute(GameState state)
    {
        return UnitSystem.SpawnUnit(state, this);
    }
}
