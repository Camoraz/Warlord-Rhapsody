using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

public class UnitStateTests : TestBase
{
    private UnitDefinition _def;

    [SetUp]
    public void SetUp()
    {
        UnitDB.Reset();
        _def = ScriptableObject.CreateInstance<UnitDefinition>();
        _def.id = "infantry";
        _def.totalHealth = 30;
        _def.totalStamina = 12;
        _def.moveCap = 4;
        UnitDB.Register("infantry", _def);
    }

    public override void TearDown()
    {
        base.TearDown();
        Object.DestroyImmediate(_def);
        UnitDB.Reset();
    }

    [Test]
    public void Spawn_Constructor_Initialises_Stats_From_Definition()
    {
        var unit = new UnitState("infantry", ownerId: 2, unitId: 7, position: new HexCoord(1, -1));

        Assert.AreEqual(7, unit.Id);
        Assert.AreEqual(2, unit.OwnerId);
        Assert.AreEqual("infantry", unit.DefinitionId);
        Assert.AreEqual(new HexCoord(1, -1), unit.Position);
        Assert.AreSame(_def, unit.Definition);

        Assert.AreEqual(30, unit.MaxHealth);
        Assert.AreEqual(30, unit.Health);
        Assert.AreEqual(12, unit.Stamina);
        Assert.AreEqual(4, unit.RemainingMoves);
    }

    [Test]
    public void Snapshot_Constructor_Overrides_Current_Values_But_Keeps_Max_From_Definition()
    {
        var unit = new UnitState("infantry", 2, 7, new HexCoord(0, 0),
                                 health: 5, stamina: 3, remainingMoves: 1);

        Assert.AreEqual(5, unit.Health);
        Assert.AreEqual(3, unit.Stamina);
        Assert.AreEqual(1, unit.RemainingMoves);
        Assert.AreEqual(30, unit.MaxHealth);
    }
}
