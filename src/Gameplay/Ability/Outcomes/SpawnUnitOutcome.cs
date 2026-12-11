using UnityEngine.Scripting.APIUpdating;
using System;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Gameplay.Ability
{
    [MovedFrom(false, sourceNamespace: "")]
    [Serializable]
    public class SpawnUnitOutcome : AbilityOutcome
    {
        public int PlayerId;
        public string DefinitionId;
        public string PositionTileKey = "targetTile";

        public override GameResult Resolve(AbilityExecutionContext runtime)
        {
            // Cast data is player input: reject, don't throw. The range lookup is the exception,
            // since a missing range means the ability asset is misconfigured.
            if (!runtime.TryGetTile(PositionTileKey, out var targetTile))
                return GameResult.Fail(new MissingAbilityTargetError(PositionTileKey));

            var state = runtime.State;

            if (!state.TryGetEntity<IReadOnlyUnitState>(runtime.CasterUnitId, out var caster))
                return GameResult.Fail(new UnitNotFoundError(runtime.CasterUnitId));

            // Automatically fetch the range defined by the step that selected this tile
            RangeDefinition rangeConstraint = runtime.GetRangeConstraint(PositionTileKey);

            if (!rangeConstraint.IsWithinRange(caster.Position, targetTile))
            {
                return GameResult.Fail(new TargetOutOfRangeError(
                    caster.Position, targetTile, rangeConstraint.MinRange, rangeConstraint.MaxRange));
            }

            // Same rules as a SpawnUnitAction (tile exists and is free, definition exists).
            // The id comes from the cast's own counter, so several spawns never collide
            // and the state is left untouched.
            return UnitSystem.Spawn(state, PlayerId, DefinitionId, targetTile, runtime.AllocateEntityId());
        }
    }
}
