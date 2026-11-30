using System.Collections.Generic;
using UnityEngine;

public enum TerrainType {
    land,
    water,
    obstacle
}

public class Edge : IReadOnlyEdge
{
    public TileState To { get; }
    public int MovementCost { get; }

    IReadOnlyTileState IReadOnlyEdge.To => To;

    public Edge(TileState to, int movementCost)
    {
        To = to;
        MovementCost = movementCost;
    }
}

public class TileState : IReadOnlyTileState
{
    public HexCoord Position { get; }
    public TerrainType TerrainType { get; internal set; }

    internal HashSet<int> MutableOccupiers { get; } = new();
    internal List<Edge> MutableOutgoing { get; } = new();

    public IReadOnlyCollection<int> EntityOccupiersIDs => MutableOccupiers;
    public IReadOnlyList<IReadOnlyEdge> Outgoing => MutableOutgoing;

    public TileState(HexCoord position, TerrainType terrainType)
    {
        Position = position;
        TerrainType = terrainType;
    }
}