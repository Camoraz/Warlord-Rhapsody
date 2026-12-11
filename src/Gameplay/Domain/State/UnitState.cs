using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    public class UnitState : EntityState, IReadOnlyUnitState, IHasHealth, IOwnedEntity
    {
        public int OwnerId { get; internal set; }

        public int Health { get; internal set; }
        public int MaxHealth { get; internal set; }

        public int Stamina { get; internal set; }
        public int RemainingMoves { get; internal set; }

        public UnitDefinition Definition { get; }

        // Normal spawn: stats come from the definition.
        public UnitState(string definitionId, int ownerId, int unitId, HexCoord position)
        {
            Definition = UnitDB.Get(definitionId);

            DefinitionId = definitionId;
            Id = unitId;
            OwnerId = ownerId;
            Position = position;

            MaxHealth = Definition.totalHealth;
            Health = MaxHealth;
            Stamina = Definition.totalStamina;
            RemainingMoves = Definition.moveCap;
        }

        // Snapshot / restore (reconnect, tests): explicit current values
        public UnitState(string definitionId, int ownerId, int unitId, HexCoord position,
                         int health, int stamina, int remainingMoves)
            : this(definitionId, ownerId, unitId, position)
        {
            Health = health;
            Stamina = stamina;
            RemainingMoves = remainingMoves;
        }

        private UnitState(UnitState source)
        {
            source.CopyBaseTo(this);
            Definition = source.Definition;
            OwnerId = source.OwnerId;
            MaxHealth = source.MaxHealth;
            Health = source.Health;
            Stamina = source.Stamina;
            RemainingMoves = source.RemainingMoves;
        }
        
        public override EntityState Clone() => new UnitState(this);
    }
}
