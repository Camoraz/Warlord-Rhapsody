using System.Collections.Generic;
using UnityEngine;

public class PlayerState {
    public readonly string Name;
    public int Money;
    public int TeamId;
    public HashSet<Vector3Int> visibleTiles = new();

    public PlayerState(string name, int teamId)
    {
        Name = name;
        TeamId = teamId;
    }
}
