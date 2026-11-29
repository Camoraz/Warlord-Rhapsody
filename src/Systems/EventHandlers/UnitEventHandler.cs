using System;
using System.Diagnostics;
using UnityEngine;

public static class UnitEventHandler
{
    public static void Apply(GameState state, UnitDamagedEvent e)
    {
        if (state.Entities.TryGetValue(e.TargetUnitId, out var entity) && entity is UnitState unit)
        {
            // Apply damage to your unit's health pool
            unit.Health -= e.DamageAmount;
            UnityEngine.Debug.Log("Unit damaged for " + e.DamageAmount + " damage");
            // Optional: Handle death if health drops <= 0
            if (unit.Health <= 0)
            {
                throw new NotImplementedException("Unit should die.");
                // Handle unit death / removal from queue and tiles
            }
        }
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
        tile.EntityOccupiersIDs.Add(e.UnitId);

        state.UnitQueue.Enqueue(e.UnitId);

        // Ids are handed out by the deciding side (UnitSystem / abilities) without touching the state.
        // Applying the spawn is what consumes the id, so the counter moves past it here.
        state.NextEntityId = Math.Max(state.NextEntityId, e.UnitId + 1);
    }
}
