using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public class InputStateMachine
    {
        private IInputState currentState;

        public InputContext Context { get; private set; }

        public void Initialize(InputContext ctx, IInputState initialState)
        {
            Context = ctx;
            SetState(initialState);
        }

        public void SetState(IInputState newState)
        {
            currentState?.Exit();
        
            currentState = newState;
            currentState?.Enter();
        }

        public void Hover(HexCoord? tile) => currentState?.OnHoverTile(tile);
        public void Click(HexCoord? tile) 
        {
            if (tile != null) currentState?.OnClickTile(tile.Value);
            else currentState?.OnClickOut();
        }
        public void CancelClick(HexCoord? tile) 
        {
            if (tile != null) currentState?.OnCancelClick(tile);
        }

        public void ClickAbility(int id)
        {
            currentState?.OnClickAbility(id);
        }
    }
}
