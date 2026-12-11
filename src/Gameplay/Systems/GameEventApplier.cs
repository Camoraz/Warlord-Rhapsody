using System;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class GameEventApplier
    {
        /// <summary>
        /// Applies every event of the beat. The state is only consistent once the whole beat is in,
        /// which is why victory is evaluated after this and never in the middle of it.
        /// </summary>
        public static void Apply(GameState state, EventBeat beat)
        {
            foreach (var e in beat.Events)
                Apply(state, e);
        }

        public static void Apply(GameState state, GameEvent e)
        {
            switch (e)
            {
                case TurnEndedEvent turnEnded:
                    TurnEventHandler.Apply(state, turnEnded);
                    break;
                case UnitMovedEvent unitMoved:
                    MovementEventHandler.Apply(state, unitMoved);
                    break;
                case UnitSpawnedEvent unitSpawned:
                    UnitEventHandler.Apply(state, unitSpawned);
                    break;
                case UnitDamagedEvent unitDamaged:
                    UnitEventHandler.Apply(state, unitDamaged);
                    break;
                case UnitDiedEvent unitDied:
                    UnitEventHandler.Apply(state, unitDied);
                    break;
                case MatchEndedEvent:
                    // Nothing to change in the game state: the match status belongs to MatchSession.
                    // The event exists so clients and replays learn the result from the same log.
                    break;
                default:
                    throw new InvalidOperationException($"No handler registered for event type: {e.GetType().FullName}");
            }
        }
    }
}
