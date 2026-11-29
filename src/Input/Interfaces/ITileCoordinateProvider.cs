using UnityEngine;

public interface ITileCoordinateProvider
{
    HexCoord TilePosition { get; }
}