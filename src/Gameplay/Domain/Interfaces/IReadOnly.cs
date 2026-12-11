using System.Collections.Generic;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    public interface IReadOnlyTileState
    {
        HexCoord Position { get; }
        TerrainType TerrainType { get; }
        IReadOnlyCollection<int> EntityOccupiersIDs { get; }
        IReadOnlyList<IReadOnlyEdge> Outgoing { get; }
    }

    public interface IReadOnlyEdge
    {
        IReadOnlyTileState To { get; }
        int MovementCost { get; }
    }

    public interface IReadOnlyPlayerState
    {
        string Name { get; }
        int Money { get; }
        int TeamId { get; }
        IReadOnlyCollection<Vector3Int> VisibleTiles { get; }
        bool IsTileVisible(Vector3Int coord);
    }

    public interface IReadOnlyEntityState
    {
        int Id { get; }
        string DefinitionId { get; }
        HexCoord Position { get; }
    }

    public interface IReadOnlyUnitState : IReadOnlyEntityState, IOwnedEntity
    {
        // OwnerId comes from IOwnedEntity, so a read-only unit can be passed to GetTeam / AreEnemies.
        int Health { get; }
        int MaxHealth { get; }
        int Stamina { get; }
        int RemainingMoves { get; }
        UnitDefinition Definition { get; }
    }

    public interface IReadOnlyGameState
    {
        int CurrentTurn { get; }
        int CurrentPlayerId { get; }
        int CurrentUnitId { get; }
        int NextEntityId { get; }

        /// <summary>Unit ids in turn order; the first one is the active unit (<see cref="CurrentUnitId"/>).</summary>
        IReadOnlyCollection<int> UnitQueue { get; }

        /// <summary>Every entity in the game (currently only units).</summary>
        IEnumerable<IReadOnlyEntityState> Entities { get; }

        bool TryGetTile(HexCoord coord, out IReadOnlyTileState tile);
        IEnumerable<IReadOnlyTileState> Tiles { get; }

        T GetEntity<T>(int id) where T : class, IReadOnlyEntityState;
        bool TryGetEntity<T>(int id, out T typedEntity) where T : class, IReadOnlyEntityState;

        bool HasPlayer(int id);
        IReadOnlyPlayerState GetPlayer(int id);
        bool AreAllies(int a, int b);
        int GetTeam(int ownerId);
        int GetTeam<T>(T entity) where T : IReadOnlyEntityState, IOwnedEntity;
        bool AreEnemies<TA, TB>(TA a, TB b)
            where TA : IReadOnlyEntityState, IOwnedEntity
            where TB : IReadOnlyEntityState, IOwnedEntity;
    }
}
