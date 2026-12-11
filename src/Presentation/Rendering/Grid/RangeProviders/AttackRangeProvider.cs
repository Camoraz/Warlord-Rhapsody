using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;

    public class AttackRangeProvider : IGridRangeProvider
    {
        private readonly ISet<HexCoord> attackTiles;
        private readonly ISet<HexCoord> validTargets;

        // Aggressive Red/Orange theme for attacks
        public Color MovementColor => new(0.9f, 0.2f, 0.2f, 0.2f);
        public Color MovementBorderColor => new(1.0f, 0.1f, 0.1f, 0.9f);

        public AttackRangeProvider(ISet<HexCoord> attackTiles, ISet<HexCoord>? validTargets = null)
        {
            this.attackTiles = attackTiles ?? new HashSet<HexCoord>();;
            this.validTargets = validTargets ?? new HashSet<HexCoord>();;
        }

        public IEnumerable<HexCoord> GetCoordinates()
        {
            // Combine both sets so the texture bounds encompass attack tiles and valid targets
            var allCoords = new HashSet<HexCoord>(attackTiles);
            foreach (var target in validTargets)
            {
                allCoords.Add(target);
            }
            return allCoords;
        }

        public void PopulateTexturePixels(Color32[] pixels, int texWidth, int minQ, int minR)
        {
            // 1. Attack range fill goes into the Red channel (.r) -> maps to moveMask in HLSL
            foreach (var coord in attackTiles)
            {
                int x = coord.Q - minQ;
                int y = coord.R - minR;
                int index = y * texWidth + x;
                pixels[index].r = 255;
            }

            // 2. Valid target highlights go into the Alpha channel (.a) -> maps to aoeMask in HLSL
            foreach (var coord in validTargets)
            {
                int x = coord.Q - minQ;
                int y = coord.R - minR;
                int index = y * texWidth + x;
                pixels[index].a = 255;
            }
        }
    }
}
