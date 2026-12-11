using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class HexDirections
    {
        public static readonly HexCoord[] All = new[]
        {
            new HexCoord( 1,  0), // Up
            new HexCoord( 1, -1), // TopLeft
            new HexCoord( 0, -1), // DownLeft
            new HexCoord(-1,  0), // Down
            new HexCoord(-1,  1), // BottomRight
            new HexCoord( 0,  1), // TopRight
        };
    }
}
