public static class MovementEventHandler
{
    public static void Apply(GameState state, UnitMovedEvent e)
    {
        var unit = state.GetEntity<UnitState>(e.UnitId);

        var oldTile = state.Tiles[unit.Position];
        oldTile.EntityOccupiersIDs.Remove(e.UnitId);

        unit.Position = e.Destination;
        unit.Stamina -= e.StaminaCost;
        unit.RemainingMoves -= e.Steps;

        var newTile = state.Tiles[unit.Position];
        newTile.EntityOccupiersIDs.Add(e.UnitId);
    }
}