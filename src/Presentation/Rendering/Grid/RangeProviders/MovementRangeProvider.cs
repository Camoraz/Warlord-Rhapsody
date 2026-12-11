using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;

    public class MovementRangeProvider : IGridRangeProvider
    {
        private readonly MovementMap movementMap;

        // Sci-fi Blue theme with custom transparency
        public Color MovementColor => new Color(0.3f, 0.6f, 0.9f, 0.15f);
        public Color MovementBorderColor => new Color(0.3f, 0.6f, 0.9f, 0.8f);

        public MovementRangeProvider(MovementMap movementMap)
        {
            this.movementMap = movementMap;
        }

        public IEnumerable<HexCoord> GetCoordinates() => movementMap.Nodes.Keys;

        public void PopulateTexturePixels(Color32[] pixels, int texWidth, int minQ, int minR)
        {
            foreach (var coord in movementMap.Nodes.Keys)
            {
                int x = coord.Q - minQ;
                int y = coord.R - minR;
                int index = y * texWidth + x;
            
                // Red channel (.r) = Movement range fill
                pixels[index].r = 255; 
            }
        }
    }
}
