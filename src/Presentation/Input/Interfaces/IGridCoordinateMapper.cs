using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    #nullable enable
    using UnityEngine;

    public interface IGridCoordinateMapper
    {
        HexCoord? WorldToGrid(Vector3 worldPos);
    }
}
