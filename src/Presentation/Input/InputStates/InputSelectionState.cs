using System.Linq;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Presentation.Input
{
    public class InputSelectionState : InputStateBase
    {
        private readonly int selectedUnitId;
        private MovementMap movementMap;
        private HexCoord selectedPosition;
        private bool isEnemy;

        public InputSelectionState(InputContext ctx, int selectedUnitId) : base(ctx)
        {
            this.selectedUnitId = selectedUnitId;
        }

        public override void Enter()
        {
            var unit = ctx.GetState().GetEntity<IReadOnlyUnitState>(selectedUnitId);

            Debug.Assert(unit != null, $"Unit with ID {selectedUnitId} could not be found.");

            // Store and highlight the initial position
            selectedPosition = unit.Position;
            ctx.View.SetSelectHighlight(selectedPosition);

            bool isTurn = ctx.GetState().CurrentUnitId == unit.Id;
            isEnemy = ctx.GetState().GetTeam(ctx.LocalPlayerId) != ctx.GetState().GetTeam(unit);
        
            if (!isEnemy && isTurn)
                movementMap = MovementSystem.Build(ctx.GetState(), unit, selectedPosition);
            else
                movementMap = null;

            ctx.View.ShowUnitInfo(unit);
            ctx.View.SetMovementRange(movementMap);
            ctx.View.LockCameraUnit(selectedUnitId);
        }

        public override void Exit()
        {
            ctx.View.HideUnitInfo();
            ctx.View.ClearRange();
            ctx.View.ClearSelectHighlight(selectedPosition);
        }

        public override void OnClickOut()
        {
            ctx.View.RemoveCameraLock();
            base.OnClickOut();
        }

        public override void OnCancelClick(HexCoord? tile)
        {
            ctx.View.RemoveCameraLock();
            base.OnCancelClick(tile);
        }

        public override void OnHoverTile(HexCoord? tile)
        {
            if (tile == null)
            {
                ctx.View.HideUnitInfo();
                return;
            }

            ctx.View.SetHoverTile(tile.Value);

            IReadOnlyGameState state = ctx.GetState();
            var found = state.TryGetTile(tile.Value, out var tileState);

            if (found && tileState.EntityOccupiersIDs.Count > 0)
            {
                int occupierId = tileState.EntityOccupiersIDs.First();
                var entity = state.GetEntity<IReadOnlyUnitState>(occupierId);

                if (entity != null)
                {
                    ctx.View.ShowUnitInfo(entity);
                }
            }
            else
            {
                var selectedUnit = state.GetEntity<IReadOnlyUnitState>(selectedUnitId);
                if (selectedUnit != null)
                {
                    ctx.View.ShowUnitInfo(selectedUnit);
                }
            }

            if (movementMap != null)
            {
                // Should show path
            }
        }

        public override void OnClickTile(HexCoord tile)
        {
            IReadOnlyGameState state = ctx.GetState();
            var found = state.TryGetTile(tile, out var tileState);
        
            // Handle clicking a tile with entities
            if (found && tileState.EntityOccupiersIDs.Count > 0)
            {
                //Debug.Log("Entity clicked");

                int clickedId = tileState.EntityOccupiersIDs.First();

                // If it's the same unit, deselect it
                if (clickedId == selectedUnitId)
                {
                    ctx.SetInputState(new InputIdleState(ctx));
                }
                else
                {
                    var clickedEntity = state.GetEntity<IReadOnlyUnitState>(clickedId);
                    if (clickedEntity != null)
                    {
                        ctx.SetInputState(new InputSelectionState(ctx, clickedId));
                    }
                }
            
                return; 
            }

            // Handle movement when clicking an empty/valid tile.
            if (movementMap == null)
            {
                ctx.SetInputState(new InputIdleState(ctx));
                return;
            }
            else
            {
                var path = MovementSystem.ReconstructPath(movementMap, tile);

                if (path == null)
                {
                    ctx.SetInputState(new InputIdleState(ctx));
                    return;
                }
                
                ctx.DispatchAction(new MoveUnitAction(ctx.LocalPlayerId, selectedUnitId, path));
            
                // Return to idle state after issuing a move order.
                ctx.SetInputState(new InputIdleState(ctx));
            }
        }

        public override void OnClickAbility(int num)
        {
            if (num < 1)
                return;

            IReadOnlyUnitState selectedUnit = ctx.GetState().GetEntity<IReadOnlyUnitState>(selectedUnitId);
            if (selectedUnit.Definition.abilities.Count() < num)
            {
                Debug.Log($"Unit only has {selectedUnit.Definition.abilities.Count()} abilities. Clicked: {num}");
                return;
            }

            int abilityIndex = num - 1; // list starts at 0
            AbilityDefinition abilityDefinition = AbilityDB.Get(selectedUnit.Definition.abilities[abilityIndex]);

            ctx.SetInputState(
                new AbilityFlowState(
                    ctx,
                    abilityDefinition,
                    selectedUnitId));

            base.OnClickAbility(num);
        }
    }
}