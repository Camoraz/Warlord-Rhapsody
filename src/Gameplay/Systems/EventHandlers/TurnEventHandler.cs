using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class TurnEventHandler
    {
        public static void Apply(GameState state, TurnEndedEvent e)
        {
            // Update turn info
            state.CurrentTurn = e.NewTurn;
            state.CurrentPlayerId = e.NextPlayerId;

            // Replace the unit queue with the snapshot from the event
            state.UnitQueue = new Queue<int>(e.UnitQueue);

            var nextUnit = state.GetEntity<UnitState>(state.CurrentUnitId);
            nextUnit.Stamina = e.NextUnitStamina;
            nextUnit.RemainingMoves = e.NextUnitRemainingMoves;
        }
    }
}
