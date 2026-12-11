using System.Collections.Generic;
using System;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class TurnSystem
    {
        public static GameResult EndTurn(IReadOnlyGameState state, EndTurnAction action)
        {
            var queue = new Queue<int>(state.UnitQueue);

            // Purge dead or missing unit IDs from the front of the queue
            while (queue.Count > 0)
            {
                int peekedId = queue.Peek();
                if (state.TryGetEntity<IReadOnlyUnitState>(peekedId, out _))
                {
                    break;
                }
                queue.Dequeue();
            }

            // If the queue became empty after clearing dead units, end round
            bool endRound = false;
            int newTurn = state.CurrentTurn;

            if (queue.Count == 0)
            {
                endRound = true;
                queue = RebuildUnitQueueCopy(state);
                newTurn++;
            }

            if (queue.Count == 0)
                return GameResult.Fail(new QueueIsEmptyError());

            // Validate the current active unit
            int currentUnitId = queue.Peek();
            var currentUnit = state.GetEntity<IReadOnlyUnitState>(currentUnitId);

            if (currentUnit.OwnerId != action.PlayerId)
            {
                return GameResult.Fail(new PlayerOutOfTurnError(
                    AttempterPlayerId: action.PlayerId,
                    CurrentPlayerId: currentUnit.OwnerId
                ));
            }

            // Dequeue the unit that just finished its turn
            queue.Dequeue();

            // If queue is now empty after dequeuing, wrap round again
            if (queue.Count == 0)
            {
                endRound = true;
                queue = RebuildUnitQueueCopy(state);
                newTurn++;
            }

            if (queue.Count == 0)
                return GameResult.Fail(new QueueIsEmptyError());

            // Peek at the actual next unit in line
            int nextUnitId = queue.Peek();
            var nextUnit = state.GetEntity<IReadOnlyUnitState>(nextUnitId);
            int nextPlayerId = nextUnit.OwnerId;

            return GameResult.Ok(
                new TurnEndedEvent(
                    nextPlayerId,
                    newTurn,
                    queue, // the event takes its own read-only snapshot
                    endRound,
                    StaminaAfterRecovery(nextUnit),
                    nextUnit.Definition.moveCap
                )
            );
        }

        private static int StaminaAfterRecovery(IReadOnlyUnitState unit)
        {
            int recovered = unit.Stamina + unit.Definition.staminaRecovery;
            return Math.Min(recovered, unit.Definition.totalStamina);
        }

        private static Queue<int> RebuildUnitQueueCopy(IReadOnlyGameState state)
        {
            var ids = BuildSortedUnitIds(state);
            return new Queue<int>(ids);
        }

        private static List<int> BuildSortedUnitIds(IReadOnlyGameState state)
        {
            var units = new List<IReadOnlyUnitState>();
            foreach (var entity in state.Entities)
            {
                if (entity is IReadOnlyUnitState unit)
                {
                    units.Add(unit);
                }
            }

            units.Sort((a, b) =>
            {
                int speedA = a.Definition.speed;
                int speedB = b.Definition.speed;

                int speedComparison = speedB.CompareTo(speedA);
                if (speedComparison != 0)
                    return speedComparison;

                return a.Id.CompareTo(b.Id);
            });

            var result = new List<int>();
            foreach (var unit in units)
                result.Add(unit.Id);

            return result;
        }
    }
}
