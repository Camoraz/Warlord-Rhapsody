using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Presentation.Input
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;

    public interface ILocalView
    {
        void SetHoverTile(HexCoord? coords);
        void ClearHover();
        void SetSelectHighlight(HexCoord coords);
        void ClearSelectHighlight(HexCoord coords);
        void ShowUnitInfo(IReadOnlyUnitState state);
        void HideUnitInfo();
        void LockCameraUnit(int unitId);
        void RemoveCameraLock();
    
        void SetMovementRange(MovementMap? movementMap);
        void SetAttackRange(ISet<HexCoord> attackTiles, ISet<HexCoord> validTargets);
        void ClearRange();
    }
}
