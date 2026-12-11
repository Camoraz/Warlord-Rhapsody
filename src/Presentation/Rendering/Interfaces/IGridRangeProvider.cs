using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;

    public interface IGridRangeProvider
    {
        /// <summary>
        /// Returns all coordinates associated with this range map so the renderer can calculate bounds.
        /// </summary>
        IEnumerable<HexCoord> GetCoordinates();

        /// <summary>
        /// Populates the Color32 texture array for this specific range type.
        /// </summary>
        void PopulateTexturePixels(Color32[] pixels, int texWidth, int minQ, int minR);

        /// <summary>
        /// Custom interior color and alpha for this specific range mode.
        /// </summary>
        Color MovementColor { get; }

        /// <summary>
        /// Custom border color and alpha for this specific range mode.
        /// </summary>
        Color MovementBorderColor { get; }
    }
}
