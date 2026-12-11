using System;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public abstract class AbilityStepStateBase : IInputState
    {
        protected readonly InputContext ctx;
        protected readonly AbilityExecutionContext abilityContext;
        protected readonly string key;
        protected readonly Action onComplete;
        protected readonly int selectedUnitId;

        protected AbilityStepStateBase(InputContext ctx, AbilityExecutionContext abilityContext, string key, Action onComplete)
        {
            this.ctx = ctx;
            this.abilityContext = abilityContext;
            this.key = key;
            this.onComplete = onComplete;
            this.selectedUnitId = abilityContext.CasterUnitId;
        }

        public virtual void Enter()
        {
            ctx.View.LockCameraUnit(selectedUnitId);
        }

        public virtual void Exit()
        {
            ctx.View.ClearRange();
        }

        public virtual void OnHoverTile(HexCoord? tile)
        {
            if (tile.HasValue)
            {
                ctx.View.SetHoverTile(tile.Value);
            }
        }

        public virtual void OnClickTile(HexCoord tile) { }

        public virtual void OnClickOut()
        {
            ReturnIdle();
        }

        public virtual void OnCancelClick(HexCoord? tile)
        {
            CancelAbility();
        }

        public virtual void OnClickAbility(int id)
        {
            // Handle switching abilities
        }

        protected void CancelAbility()
        {
            Debug.Log("Ability selection cancelled. Returning to idle.");
            ctx.SetInputState(new InputSelectionState(ctx, selectedUnitId));
        }

        protected void ReturnIdle()
        {
            ctx.SetInputState(new InputIdleState(ctx));
        }
    }
}
