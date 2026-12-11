using UnityEngine.Scripting.APIUpdating;
using System;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Gameplay.Ability
{
    [MovedFrom(false, sourceNamespace: "")]
    [Serializable]
    public class DamageOutcome : AbilityOutcome
    {
        public AttackDefinition attack;
        public string TargetUnitKey = "targetUnit";

        public override GameResult Resolve(AbilityExecutionContext runtime)
        {
            // Everything below that comes from the cast (target key, unit ids) is player input and
            // answers with a rejection. The range lookup is different: a missing range means the
            // ability asset is misconfigured, so it throws.
            if (!runtime.TryGetUnit(TargetUnitKey, out int targetId))
                return GameResult.Fail(new MissingAbilityTargetError(TargetUnitKey));

            var state = runtime.State;

            if (!state.TryGetEntity<IReadOnlyUnitState>(runtime.CasterUnitId, out var caster))
                return GameResult.Fail(new UnitNotFoundError(runtime.CasterUnitId));

            if (!state.TryGetEntity<IReadOnlyUnitState>(targetId, out var target))
                return GameResult.Fail(new UnitNotFoundError(targetId));

            // Automatically fetch the range defined by the step that selected TargetUnitKey
            RangeDefinition rangeConstraint = runtime.GetRangeConstraint(TargetUnitKey);

            if (!rangeConstraint.IsWithinRange(caster.Position, target.Position))
            {
                return GameResult.Fail(new TargetOutOfRangeError(
                    caster.Position, target.Position, rangeConstraint.MinRange, rangeConstraint.MaxRange));
            }

            return GameResult.Ok(new UnitDamagedEvent(
                runtime.CasterUnitId,
                targetId,
                attack.BaseDamage
            ));
        }
    }
}
