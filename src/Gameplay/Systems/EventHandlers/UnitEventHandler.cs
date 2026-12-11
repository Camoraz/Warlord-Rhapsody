using System;
using System.Linq;
using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class UnitEventHandler
    {
        public static void Apply(GameState state, UnitDamagedEvent e)
        {
            if (state.Entities.TryGetValue(e.TargetUnitId, out var entity) && entity is UnitState unit)
            {
                // Dying is not decided here: DeathSystem emits a UnitDiedEvent right after a lethal hit.
                unit.Health = Math.Max(0, unit.Health - e.DamageAmount);
            }
        }

        public static void Apply(GameState state, UnitDiedEvent e)
        {
            if (!state.Entities.TryGetValue(e.UnitId, out var entity) || !(entity is UnitState unit))
                throw new InvalidOperationException($"Cannot kill unit {e.UnitId}: no such unit.");

            state.Tiles[unit.Position].MutableOccupiers.Remove(e.UnitId);
            state.Entities.Remove(e.UnitId);

            // Keep the turn order free of dead ids. Queue<T> cannot remove from the middle, so rebuild it.
            state.UnitQueue = new Queue<int>(state.UnitQueue.Where(id => id != e.UnitId));
        }

        public static void Apply(GameState state, UnitSpawnedEvent e)
        {
            // Guard against duplicate unit IDs / accidental overwrites
            if (state.Entities.ContainsKey(e.UnitId))
            {
                var existingEntity = state.Entities[e.UnitId];
                throw new System.InvalidOperationException(
                    $"[ID COLLISION] Cannot spawn unit {e.UnitId} ({e.DefinitionId}). " +
                    $"ID is already taken by existing entity: {existingEntity.GetType().Name} (Definition: {existingEntity.DefinitionId}) at {existingEntity.Position}."
                );
            }

            var unit = new UnitState(
                definitionId: e.DefinitionId,
                ownerId: e.PlayerId,
                unitId: e.UnitId,
                position: e.Position
            );

            state.Entities[e.UnitId] = unit;

            var tile = state.Tiles[e.Position];
            tile.MutableOccupiers.Add(e.UnitId);

            state.UnitQueue.Enqueue(e.UnitId);

            // Ids are handed out by the deciding side (UnitSystem / abilities) without touching the state.
            // Applying the spawn is what consumes the id, so the counter moves past it here.
            state.NextEntityId = Math.Max(state.NextEntityId, e.UnitId + 1);
        }
    }
}
