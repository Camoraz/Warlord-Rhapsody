using UnityEngine;

public abstract class EntityState : IReadOnlyEntityState
{
    public int Id { get; internal set; }
    public string DefinitionId { get; internal set; }
    public HexCoord Position { get; internal set; }
}