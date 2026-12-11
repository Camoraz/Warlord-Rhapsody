using System.Linq;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public class InputIdleState : InputStateBase
    {
        public InputIdleState(InputContext ctx) : base(ctx) { }

        public override void OnHoverTile(HexCoord? tile)
        {
            ctx.View.SetHoverTile(tile);

            if (!tile.HasValue)
                return;

            IReadOnlyGameState state = ctx.GetState();
            var found = state.TryGetTile(tile.Value, out var tileState);

            if (found && tileState.EntityOccupiersIDs.Count > 0)
            {
                int occupierId = tileState.EntityOccupiersIDs.First();
            
                var unit = state.GetEntity<IReadOnlyUnitState>(occupierId);

                if (unit != null)
                {
                    ctx.View.ShowUnitInfo(unit);
                    Debug.Log("Unit team: " + state.GetTeam(unit) + 
                    " owner: " + unit.OwnerId);
                }
                else
                {
                    ctx.View.HideUnitInfo();
                }
            }
            else
            {
                ctx.View.HideUnitInfo();
            }
        }

        public override void OnClickTile(HexCoord tile)
        {
            //Debug.Log($"Clicked tile {tile}");

            IReadOnlyGameState state = ctx.GetState();
            var found = state.TryGetTile(tile, out var tileState);

            if (found && tileState.EntityOccupiersIDs.Count > 0)
            {
                //Debug.Log("Entity clicked");
                int occupierId = tileState.EntityOccupiersIDs.First();

                // Ensure the clicked entity is actually a unit before selecting it
                var unit = state.GetEntity<IReadOnlyUnitState>(occupierId);
                if (unit != null)
                {
                    ctx.SetInputState(new InputSelectionState(ctx, occupierId));
                }
            }
        }
    }
}
