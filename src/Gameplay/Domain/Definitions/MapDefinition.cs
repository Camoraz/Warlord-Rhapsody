/// <summary>
/// Should fully define a map on the logical level. ATM it's flat.
/// </summary>

using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    [System.Serializable]
    public class MapDefinition
    {
        public int Width;
        public int Height;

        public MapDefinition(int width, int height)
        {
            Width = width;
            Height = height;
        }
    }
}
