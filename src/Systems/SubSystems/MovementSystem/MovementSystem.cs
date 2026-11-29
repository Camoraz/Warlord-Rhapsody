using System.Collections.Generic;
using UnityEngine;

public static class MovementSystem
{
    public static GameResult MoveUnit(GameState state, MoveUnitAction move)
    {
        if (!state.TryGetEntity<UnitState>(move.UnitId, out var unit))
        {
            return GameResult.Fail(new UnitNotFoundError(move.UnitId));
        }

        if (unit.OwnerId != move.PlayerId)
        {
            return GameResult.Fail(new NotYourUnitError(move.PlayerId, unit.OwnerId));
        }

        // move.Path can never be null: MoveUnitAction takes a defensive copy and rejects null.
        if (move.Path.Count == 0)
            return GameResult.Fail(new EmptyPathError());

        foreach (var coord in move.Path)
        {
            if (!state.Tiles.ContainsKey(coord))
                return GameResult.Fail(new PathOutOfBoundsError(move.Path));
        }

        if (move.Path[0] != unit.Position)
            return GameResult.Fail(
                new PathDoesNotStartAtUnitError(
                    Path: move.Path,
                    UnitPosition: unit.Position,
                    PathStart: move.Path[0]));

        int totalCost = 0;
        var current = unit.Position;

        for (int i = 1; i < move.Path.Count; i++)
        {
            var next = move.Path[i];

            if (!state.Tiles.TryGetValue(current, out var currentTile))
                return GameResult.Fail(new PathOutOfBoundsError(move.Path));

            Edge edge = currentTile.Outgoing.Find(e => e.To.Position == next);

            if (edge == null)
                return GameResult.Fail(new UnconnectedPathError(move.Path, move.Path[i-1], next));

            if (!CanEnter(state, unit, next))
                return GameResult.Fail(new PathBlockedError(move.Path, next));

            var budgetError = CheckMovementBudget(unit, staminaSpentBefore: totalCost, steps: i);
            if (budgetError != null)
                return GameResult.Fail(budgetError);

            totalCost += StepCost(edge, unit);

            current = next;
        }

        return GameResult.Ok(new UnitMovedEvent(move.UnitId, move.Path, totalCost));
    }

    public static MovementMap Build(GameState state, UnitState unit, HexCoord start)
    {
        var map = new MovementMap();

        var frontier = new Queue<HexCoord>();
        frontier.Enqueue(start);

        map.Nodes[start] = new NodeData
        {
            Cost = 0,
            Steps = 0,
            CameFrom = start
        };

        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            var currentNode = map.Nodes[current];

            var currentTile = state.Tiles[current];

            foreach (var edge in currentTile.Outgoing)
            {
                var nextTile = edge.To;
                var next = nextTile.Position;

                if (!CanEnter(state, unit, next))
                {
                    continue;
                }

                int newSteps = currentNode.Steps + 1;

                if (CheckMovementBudget(unit, staminaSpentBefore: currentNode.Cost, newSteps) != null)
                {
                    continue;
                }

                int newCost = currentNode.Cost + StepCost(edge, unit);

                if (!map.Nodes.ContainsKey(next))
                {
                    map.Nodes[next] = new NodeData
                    {
                        Cost = newCost,
                        Steps = newSteps,
                        CameFrom = current
                    };

                    frontier.Enqueue(next);
                }
            }
        }

        return map;
    }

    public static List<HexCoord> ReconstructPath(MovementMap map, HexCoord target)
    {
        if (!map.Nodes.ContainsKey(target))
            return null;

        var path = new List<HexCoord>();
        var current = target;

        while (true)
        {
            path.Add(current);

            var node = map.Nodes[current];

            if (node.CameFrom == current)
                break;

            current = node.CameFrom;
        }

        path.Reverse();
        return path;
    }

    // Each tile entered is its own sub-action: it is allowed while the unit still has
    // stamina left before taking it, and its full cost is paid even if that goes negative.
    // Shared by the reachable-area preview (Build) and the authoritative validation (MoveUnit).
    private static GameError CheckMovementBudget(UnitState unit, int staminaSpentBefore, int steps)
    {
        int staminaLeft = unit.Stamina - staminaSpentBefore;
        if (staminaLeft <= 0)
            return new NoStaminaLeftError(staminaLeft);

        if (steps > unit.RemainingMoves)
            return new NotEnoughMovementError(steps, unit.RemainingMoves);

        return null;
    }

    private static int StepCost(Edge edge, UnitState unit)
    {
        return edge.MovementCost + unit.Definition.moveCost;
    }

    private static bool CanEnter(GameState state, UnitState unit, HexCoord pos)
    {
        if (!state.Tiles.TryGetValue(pos, out var tile))
            return false;

        if (tile.EntityOccupiersIDs.Count > 0)
            return false;

        return true;
    }
}