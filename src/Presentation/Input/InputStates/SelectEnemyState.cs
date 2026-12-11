using System.Collections.Generic;
using System.Linq;
using System;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public class SelectEnemyState : AbilityStepStateBase
    {
        private readonly HashSet<HexCoord> validTiles = new();
        private readonly HashSet<HexCoord> validUnitPositions = new();

        public SelectEnemyState(InputContext ctx, AbilityExecutionContext abilityContext, string key, Action onComplete) 
            : base(ctx, abilityContext, key, onComplete) { }

        public override void Enter()
        {
            base.Enter();
            Debug.Log("Select Enemy State enter");

            var state = ctx.GetState();
            var casterPos = state.GetEntity<IReadOnlyUnitState>(selectedUnitId).Position;
            var rangeConstraint = abilityContext.GetRangeConstraint(key);

            validTiles.Clear();
            validUnitPositions.Clear();

            int casterTeam = state.GetTeam(abilityContext.PlayerId); // resolve once, outside the loop

            foreach (var tileCoord in casterPos.GetCoordsInRange(rangeConstraint.MinRange, rangeConstraint.MaxRange))
            {
                if (!state.TryGetTile(tileCoord, out var tileState))
                    continue;

                validTiles.Add(tileCoord);

                foreach (var entityId in tileState.EntityOccupiersIDs)
                {
                    if (!state.TryGetEntity<IReadOnlyUnitState>(entityId, out var unit))
                        continue;

                    if (state.GetTeam(unit) != casterTeam)
                        validUnitPositions.Add(unit.Position);
                }
            }

            ctx.View.SetAttackRange(validTiles, validUnitPositions);
        }

        public override void OnClickTile(HexCoord tile)
        {
            if (!validTiles.Contains(tile))
            {
                ReturnIdle();
                return;
            }

            var state = ctx.GetState();

            if (!state.TryGetTile(tile, out var tileState) || tileState.EntityOccupiersIDs.Count == 0)
            {
                CancelAbility();
                return;
            }

            int occupierId = tileState.EntityOccupiersIDs.First();
            var clickedUnit = state.GetEntity<IReadOnlyUnitState>(occupierId);

            if (state.GetTeam(clickedUnit) == state.GetTeam(abilityContext.PlayerId))
            {
                ctx.SetInputState(new InputSelectionState(ctx, clickedUnit.Id));
                return;
            }
        
            Debug.Log("Clicked valid enemy unit!");
            abilityContext.SetUnit(key, clickedUnit.Id);
            onComplete?.Invoke(); // Move to the next step
        }

        public override void OnHoverTile(HexCoord? tile)
        {
            base.OnHoverTile(tile); // Handles basic hover tile view update

            if (!tile.HasValue) return;

            var state = ctx.GetState();
            if (state.TryGetTile(tile.Value, out var tileState) && tileState.EntityOccupiersIDs.Count > 0)
            {
                int occupierId = tileState.EntityOccupiersIDs.First();
                var unit = state.GetEntity<IReadOnlyUnitState>(occupierId);
                if (unit != null)
                {
                    ctx.View.ShowUnitInfo(unit);
                }
            }
        }
    }
}
