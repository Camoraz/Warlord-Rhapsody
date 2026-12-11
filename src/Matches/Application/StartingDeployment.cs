using System;
using System.Collections.Generic;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Matches.Application
{
    /// <summary>
    /// Where each player's starting units go. Placeholder until game modes own their setup rules:
    /// every seat gets the same number of the same unit, grouped around its own corner of the map.
    ///
    /// Pure: it only plans (a list of <see cref="SpawnUnitAction"/>); <see cref="MatchService"/>
    /// runs the plan through the match session so the spawns are recorded like any other action.
    /// </summary>
    public static class StartingDeployment
    {
        public const string DefaultUnitId = "orc_club";
        public const int DefaultUnitsPerPlayer = 3;

        /// <summary>
        /// Spawns in round-robin order (seat 1's first unit, seat 2's first unit, ... then second
        /// units), because spawn order becomes turn order and this keeps the players alternating.
        /// </summary>
        /// <exception cref="InvalidOperationException">The map has no room for everyone.</exception>
        public static IReadOnlyList<SpawnUnitAction> Plan(
            MatchConfiguration config, MapDefinition map,
            string unitId = DefaultUnitId, int unitsPerPlayer = DefaultUnitsPerPlayer)
        {
            int radius = map.Width; // GameStateFactory builds a hexagon of this radius
            var seats = config.Seats;
            var taken = new HashSet<HexCoord>();
            var spotsPerSeat = new List<List<HexCoord>>();

            for (int i = 0; i < seats.Count; i++)
            {
                var anchor = Anchor(i, seats.Count, radius);
                var spots = new List<HexCoord>();
                for (int u = 0; u < unitsPerPlayer; u++)
                {
                    var spot = NearestFree(anchor, radius, taken);
                    taken.Add(spot);
                    spots.Add(spot);
                }
                spotsPerSeat.Add(spots);
            }

            var plan = new List<SpawnUnitAction>();
            for (int u = 0; u < unitsPerPlayer; u++)
                for (int i = 0; i < seats.Count; i++)
                    plan.Add(new SpawnUnitAction(seats[i].PlayerId, unitId, spotsPerSeat[i][u]));

            return plan;
        }

        /// <summary>
        /// A point near one of the six corners. Seats are spread over the corners (two seats land on
        /// opposite corners, three on every second one, and so on).
        /// </summary>
        private static HexCoord Anchor(int seatIndex, int seatCount, int radius)
        {
            var directions = HexDirections.All;
            var direction = directions[seatIndex * directions.Length / seatCount];

            var anchor = new HexCoord(0, 0);
            for (int step = 0; step < Math.Max(0, radius - 1); step++)
                anchor += direction;
            return anchor;
        }

        private static HexCoord NearestFree(HexCoord anchor, int radius, HashSet<HexCoord> taken)
        {
            for (int ring = 0; ring <= 2 * radius; ring++)
                foreach (var candidate in anchor.GetCoordsInRange(ring, ring))
                    if (OnMap(candidate, radius) && !taken.Contains(candidate))
                        return candidate;

            throw new InvalidOperationException("The map has no room for the starting units.");
        }

        private static bool OnMap(HexCoord c, int radius) =>
            Math.Abs(c.Q) <= radius && Math.Abs(c.R) <= radius && Math.Abs(c.S) <= radius;
    }
}