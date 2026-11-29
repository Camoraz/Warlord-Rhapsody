using UnityEngine;

public class UnitState : EntityState, IHasHealth, IOwnedEntity
{
    public int OwnerId { get; set; }

    public int Health { get; set; }
    public int MaxHealth { get; set; }

    public int Stamina { get; set; }
    public int RemainingMoves { get; set; }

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
}