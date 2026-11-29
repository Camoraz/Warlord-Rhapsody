using System.Collections.Generic;
using UnityEngine;

public enum TerrainType {
    land,
    water,
    obstacle
}

public class Edge
{
    public TileState To;
    public int MovementCost;
}

public class TileState
{
    public HexCoord Position { get; }

    public TerrainType TerrainType { get; private set; }

    public HashSet<int> EntityOccupiersIDs { get; private set; } = new HashSet<int>();

    public List<Edge> Outgoing { get; private set; }

    public TileState(HexCoord position, TerrainType terrainType)
    {
        Position = position;
        TerrainType = terrainType;

        EntityOccupiersIDs = new();
        Outgoing = new();
    }
}