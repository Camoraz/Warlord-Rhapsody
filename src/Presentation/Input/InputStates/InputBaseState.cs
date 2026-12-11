using System.Globalization;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public abstract class InputStateBase : IInputState
    {
        protected readonly InputContext ctx;

        protected InputStateBase(InputContext ctx)
        {
            this.ctx = ctx;
        }

        public virtual void Enter() { }
        public virtual void Exit() { }

        public virtual void OnHoverTile(HexCoord? tile)
        {
            if (tile.HasValue)
                ctx.View.SetHoverTile(tile);
        }
        public virtual void OnClickTile(HexCoord tile) { }
    
        public virtual void OnClickOut()
        {
            ctx.SetInputState(new InputIdleState(ctx));
        }

        public virtual void OnCancelClick(HexCoord? tile)
        {
            ctx.SetInputState(new InputIdleState(ctx));
        }

        public virtual void OnClickAbility(int id)
        {
            Debug.Log($"Clicked ability {id}");
        }
    }
}
