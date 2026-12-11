using System;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Ability
{
    [Serializable]
    public struct RangeDefinition
    {
        public int MinRange;
        public int MaxRange;

        public RangeDefinition(int innerRadius, int outerRadius)
        {
            MinRange = innerRadius;
            MaxRange = outerRadius;
        }

        public readonly bool IsWithinRange(HexCoord origin, HexCoord target)
        {
            int distance = origin.DistanceTo(target);
            return distance >= MinRange && distance <= MaxRange;
        }
    }
}
