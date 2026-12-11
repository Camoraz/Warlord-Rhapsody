using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    public abstract class EntityState : IReadOnlyEntityState
{
    public string DefinitionId { get; internal set; }
    public int Id { get; internal set; }
    public HexCoord Position { get; internal set; }

    public virtual EntityState Clone() => (EntityState)MemberwiseClone();

    protected void CopyBaseTo(EntityState target)
    {
        target.DefinitionId = DefinitionId;
        target.Id = Id;
        target.Position = Position;
    }
}
}
