using UnityEngine;

public abstract class EntityState
{
    public int Id { get; set; }
    public HexCoord Position;

    public string DefinitionId;
}
