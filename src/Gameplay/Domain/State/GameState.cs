/// <summary>
/// Logical container of game state.
/// </summary>

using System.Collections.Generic;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    public class GameState : IReadOnlyGameState
    {
        public const int NeutralTeam = -1;
        public const int NoOwner = -1;

        public int CurrentTurn { get; internal set; }
        public int CurrentPlayerId { get; internal set; }
        public int CurrentUnitId => UnitQueue.Peek();
        public int NextEntityId { get; internal set; } = 1;

        internal Dictionary<HexCoord, TileState> Tiles = new();
        internal Dictionary<int, EntityState> Entities = new();
        internal Dictionary<int, PlayerState> Players = new();
        internal Queue<int> UnitQueue = new();

        public GameState Clone()
        {
            var clone = new GameState
            {
                CurrentTurn = CurrentTurn,
                CurrentPlayerId = CurrentPlayerId,
                NextEntityId = NextEntityId,
                UnitQueue = new Queue<int>(UnitQueue),
                Tiles = new Dictionary<HexCoord, TileState>(Tiles.Count),
                Entities = new Dictionary<int, EntityState>(Entities.Count),
                Players = new Dictionary<int, PlayerState>(Players.Count)
            };

            foreach (var kvp in Tiles)
            {
                clone.Tiles.Add(kvp.Key, kvp.Value.CloneWithoutEdges());
            }

            // Re-link graph edges to the cloned TileState instances
            foreach (var kvp in Tiles)
            {
                var sourceTile = kvp.Value;
                var clonedTile = clone.Tiles[kvp.Key];

                clonedTile.MutableOutgoing.Capacity = sourceTile.MutableOutgoing.Count;
                foreach (var edge in sourceTile.MutableOutgoing)
                {
                    var clonedTarget = clone.Tiles[edge.To.Position];
                    clonedTile.MutableOutgoing.Add(new Edge(clonedTarget, edge.MovementCost));
                }
            }

            foreach (var kvp in Entities)
            {
                clone.Entities.Add(kvp.Key, kvp.Value.Clone());
            }

            foreach (var kvp in Players)
            {
                clone.Players.Add(kvp.Key, kvp.Value.Clone());
            }

            return clone;
        }

        public static GameState From(IReadOnlyGameState state) => state switch
        {
            GameState concrete => concrete.Clone(),
            null => throw new System.ArgumentNullException(nameof(state)),
            _ => throw new System.NotSupportedException($"Cannot copy state of type {state.GetType().Name}.")
        };

        IReadOnlyCollection<int> IReadOnlyGameState.UnitQueue => UnitQueue;

        IEnumerable<IReadOnlyEntityState> IReadOnlyGameState.Entities => Entities.Values;

        // Concrete lookup for code that owns the state (factory, event handlers, tests).
        public bool TryGetTile(HexCoord coord, out TileState tile) => Tiles.TryGetValue(coord, out tile);

        bool IReadOnlyGameState.TryGetTile(HexCoord coord, out IReadOnlyTileState tile)
        {
            if (Tiles.TryGetValue(coord, out var concreteTile))
            {
                tile = concreteTile;
                return true;
            }
            tile = null;
            return false;
        }

        IEnumerable<IReadOnlyTileState> IReadOnlyGameState.Tiles => Tiles.Values;

        T IReadOnlyGameState.GetEntity<T>(int id)
        {
            if (Entities.TryGetValue(id, out var entity) && entity is T typedEntity)
                return typedEntity;

            throw new KeyNotFoundException(
                $"Entity with ID {id} (expected type: {typeof(T).Name}) was not found or type mismatched."
            );
        }

        bool IReadOnlyGameState.TryGetEntity<T>(int id, out T typedEntity)
        {
            typedEntity = null;
            if (Entities.TryGetValue(id, out var entity) && entity is T match)
            {
                typedEntity = match;
                return true;
            }
            return false;
        }

        IReadOnlyPlayerState IReadOnlyGameState.GetPlayer(int id) => GetPlayer(id);

        public int GetTeam(int ownerId) =>
            ownerId == NoOwner ? NeutralTeam : GetPlayer(ownerId).TeamId;

        public int GetTeam<T>(T entity) where T : IReadOnlyEntityState, IOwnedEntity =>
            GetTeam(entity.OwnerId);
    
        public bool AreEnemies<TA, TB>(TA a, TB b)
            where TA : IReadOnlyEntityState, IOwnedEntity
            where TB : IReadOnlyEntityState, IOwnedEntity =>
            GetTeam(a) != GetTeam(b);

        public T GetEntity<T>(int id) where T : EntityState
        {
            if (Entities.TryGetValue(id, out var entity) && entity is T typedEntity)
            {
                return typedEntity;
            }
            throw new KeyNotFoundException(
                $"Entity with ID {id} (expected type: {typeof(T).Name}) was not found or type mismatched."
            );
        }

        public bool TryGetEntity<T>(int id, out T typedEntity) where T : EntityState
        {
            typedEntity = null;
            if (Entities.TryGetValue(id, out var entity) && entity is T match)
            {
                typedEntity = match;
                return true;
            }
            return false;
        }

        public bool HasPlayer(int id) => Players.ContainsKey(id);

        public PlayerState GetPlayer(int id)
        {
            if (Players.TryGetValue(id, out var p)) return p;
            throw new KeyNotFoundException($"Player {id} is not registered in this GameState.");
        }

        public bool AreAllies(int a, int b) =>
            Players.TryGetValue(a, out var pa) && Players.TryGetValue(b, out var pb) && pa.TeamId == pb.TeamId;

        public int GetTeam(UnitState unit) => GetTeam(unit.OwnerId);

        public bool AreEnemies(UnitState a, UnitState b) => GetTeam(a) != GetTeam(b);
    }
}
