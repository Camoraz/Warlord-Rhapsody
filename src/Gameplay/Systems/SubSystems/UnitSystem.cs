using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class UnitSystem
    {
        public static GameResult SpawnUnit(IReadOnlyGameState state, SpawnUnitAction action)
        {
            return Spawn(state, action.PlayerId, action.DefinitionId, action.Position, state.NextEntityId);
        }

        /// <summary>
        /// Validates and describes a spawn with an explicit unit id. Shared by <see cref="SpawnUnitAction"/>
        /// and abilities that spawn units, so both enforce the same rules. Pure: it never mutates
        /// <paramref name="state"/>, and everything the event needs to be applied safely is checked here.
        /// </summary>
        public static GameResult Spawn(
            IReadOnlyGameState state, int playerId, string definitionId, HexCoord position, int unitId)
        {
            if (!state.TryGetTile(position, out var tile))
                return GameResult.Fail(new TileNotFoundError(position));

            if (tile.EntityOccupiersIDs.Count > 0)
                return GameResult.Fail(new TileOccupiedError(position));

            if (!UnitDB.TryGet(definitionId, out _))
                return GameResult.Fail(new UnitDefinitionNotFoundError(definitionId));

            return GameResult.Ok(new UnitSpawnedEvent(playerId, unitId, definitionId, position));
        }
    }
}
