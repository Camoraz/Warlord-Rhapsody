using System;

public static class GameEventApplier
{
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
            default:
                throw new InvalidOperationException($"No handler registered for event type: {e.GetType().FullName}");
        }
    }
}
