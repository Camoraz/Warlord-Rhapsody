using System.Collections.Generic;
using System;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    [Serializable]
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        // Cube coordinate S (since q + r + s = 0)
        public int S => -Q - R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public static HexCoord FromCube(int q, int r, int s)
        {
            Debug.Assert(q + r + s == 0, $"Invalid cube coordinates: ({q}, {r}, {s}) do not sum to 0!");
            return new HexCoord(q, r);
        }

        /// <summary>
        /// Returns the grid distance between this coordinate and another.
        /// </summary>
        public int DistanceTo(HexCoord other)
        {
            return Mathf.Max(
                Mathf.Abs(Q - other.Q),
                Mathf.Abs(R - other.R),
                Mathf.Abs(S - other.S)
            );
        }

        public static HexCoord operator +(HexCoord left, HexCoord right)
        {
            return new HexCoord(left.Q + right.Q, left.R + right.R);
        }

        // Vector subtraction operator (-)
        public static HexCoord operator -(HexCoord left, HexCoord right)
        {
            return new HexCoord(left.Q - right.Q, left.R - right.R);
        }

        // Negation operator (-)
        public static HexCoord operator -(HexCoord coord)
        {
            return new HexCoord(-coord.Q, -coord.R);
        }

        /// <summary>
        /// Returns all valid hex coordinates within a specified min and max range from this coordinate.
        /// </summary>
        public IEnumerable<HexCoord> GetCoordsInRange(int minRange, int maxRange)
        {
            for (int dq = -maxRange; dq <= maxRange; dq++)
            {
                int rMin = Math.Max(-maxRange, -dq - maxRange);
                int rMax = Math.Min(maxRange, -dq + maxRange);
            
                for (int dr = rMin; dr <= rMax; dr++)
                {
                    var neighbor = new HexCoord(Q + dq, R + dr);
                    int distance = DistanceTo(neighbor);
                
                    if (distance >= minRange && distance <= maxRange)
                    {
                        yield return neighbor;
                    }
                }
            }
        }

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Q, R);

        public static bool operator ==(HexCoord left, HexCoord right) => left.Equals(right);
        public static bool operator !=(HexCoord left, HexCoord right) => !left.Equals(right);

        public override string ToString() => $"({Q}, {R})";
    }
}
