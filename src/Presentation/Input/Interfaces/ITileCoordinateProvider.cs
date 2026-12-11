using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public interface ITileCoordinateProvider
    {
        HexCoord TilePosition { get; }
    }
}
