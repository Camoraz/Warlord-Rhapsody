/// <summary>
/// Logical container of game state.
/// </summary>

using System.Collections.Generic;
using UnityEngine;

public class GameState
{
    public int CurrentTurn;
    public int CurrentPlayerId;
    public int CurrentUnitId => UnitQueue.Peek();
    public int NextEntityId = 1;

    public Dictionary<HexCoord, TileState> Tiles = new();
    
    public Dictionary<int, EntityState> Entities = new();

    public Dictionary<int, PlayerState> Players = new();

    public Queue<int> UnitQueue = new();

    /// <summary>
    /// Gets an entity and casts it to the requested type.
    /// Throws exception if wrong type or not found.
    /// </summary>
    public T GetEntity<T>(int id) where T : EntityState
    {
        if (Entities.TryGetValue(id, out var entity) && entity is T typedEntity)
        {
            return typedEntity;
        }
        throw new System.Collections.Generic.KeyNotFoundException(
            $"Entity with ID {id} (expected type: {typeof(T).Name}) was not found or type mismatched."
        );
    }

    /// <summary>
    /// Tries to get an entity of a specific type. Returns true if found and matches the type.
    /// </summary>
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


    public const int NeutralTeam = -1;
    public const int NoOwner = -1;

    public int GetTeam(int ownerId) =>
        ownerId == NoOwner ? NeutralTeam : GetPlayer(ownerId).TeamId;

    public int GetTeam(UnitState unit) => GetTeam(unit.OwnerId);

    public bool AreEnemies(UnitState a, UnitState b) => GetTeam(a) != GetTeam(b);
}
