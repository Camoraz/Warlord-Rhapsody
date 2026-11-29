/// <summary>
/// Should fully define a map on the logical level. ATM it's flat.
/// </summary>

using UnityEngine;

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
