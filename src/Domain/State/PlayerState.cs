using System.Collections.Generic;
using UnityEngine;

public class PlayerState : IReadOnlyPlayerState
{
    public string Name { get; }
    public int Money { get; internal set; }
    public int TeamId { get; internal set; }

    internal HashSet<Vector3Int> MutableVisibleTiles { get; } = new();
    public IReadOnlyCollection<Vector3Int> VisibleTiles => MutableVisibleTiles;

    public PlayerState(string name, int teamId)
    {
        Name = name;
        TeamId = teamId;
    }

    public bool IsTileVisible(Vector3Int coord) => MutableVisibleTiles.Contains(coord);
}
