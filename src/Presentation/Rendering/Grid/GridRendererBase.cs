using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Presentation.Input;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;

    public abstract class GridRendererBase : MonoBehaviour, IGridCoordinateMapper
    {
        [Header("Grid Configuration")]
        [SerializeField] protected float radius = 0.5808705f;

        public abstract void Initialize(IReadOnlyGameState state);
    
        // Updated to accept IGridRangeProvider instead of MovementMap
        public abstract void UpdateVisuals(
            HexCoord? hoverCoord, 
            ISet<HexCoord> selectedCoords, 
            IGridRangeProvider? rangeProvider
        );

        public abstract Vector3 GridToWorld(HexCoord coords);
        public abstract bool TryGetTile(HexCoord coords, out Vector3 worldPos);

        public virtual HexCoord? WorldToGrid(Vector3 worldPos)
        {
            float q = (2f / 3f * worldPos.x) / radius;
            float r = ((Mathf.Sqrt(3f) / 3f) * worldPos.z - (1f / 3f) * worldPos.x) / radius;

            return HexRound(q, r);
        }

        protected HexCoord HexRound(float fq, float fr)
        {
            float fz = -fq - fr;

            int rq = Mathf.RoundToInt(fq);
            int rr = Mathf.RoundToInt(fr);
            int rz = Mathf.RoundToInt(fz);

            float qDiff = Mathf.Abs(rq - fq);
            float rDiff = Mathf.Abs(rr - fr);
            float zDiff = Mathf.Abs(rz - fz);

            if (qDiff > rDiff && qDiff > zDiff)
                rq = -rr - rz;
            else if (rDiff > zDiff)
                rr = -rq - rz;
            else
                rz = -rq - rr;

            return new HexCoord(rq, rr);
        }
    }
}
