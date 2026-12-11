using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

public class GameStateTests : TestBase
{
    #region Setup & Helpers

    // Minimal non-unit entity, to exercise type-mismatch behaviour.
    private class DummyEntity : EntityState { }

    private GameState _state;
    private readonly List<UnitDefinition> _defs = new();

    [SetUp]
    public void SetUp()
    {
        UnitDB.Reset();
        var def = ScriptableObject.CreateInstance<UnitDefinition>();
        def.id = "infantry";
        def.totalHealth = 10;
        UnitDB.Register("infantry", def);
        _defs.Add(def);

        _state = new GameState();
        _state.Players[1] = new PlayerState("Alice", teamId: 0);
        _state.Players[2] = new PlayerState("Bob", teamId: 0);   // ally of 1
        _state.Players[3] = new PlayerState("Carol", teamId: 1); // enemy of 1 and 2
    }

    public override void TearDown()
    {
        base.TearDown();
        foreach (var d in _defs) Object.DestroyImmediate(d);
        _defs.Clear();
        UnitDB.Reset();
    }

    private UnitState AddUnit(int id, int owner)
    {
        var unit = new UnitState("infantry", owner, id, new HexCoord(0, 0));
        _state.Entities[id] = unit;
        return unit;
    }

    #endregion

    #region Teams

    [Test]
    public void GetTeam_Returns_Team_Of_Owner()
    {
        Assert.AreEqual(0, _state.GetTeam(1));
        Assert.AreEqual(1, _state.GetTeam(3));
    }

    [Test]
    public void GetTeam_NoOwner_Is_Neutral()
    {
        Assert.AreEqual(GameState.NeutralTeam, _state.GetTeam(GameState.NoOwner));
    }

    [Test]
    public void GetTeam_Unknown_Player_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => _state.GetTeam(99));
    }

    [Test]
    public void AreAllies_Same_Team_True_Different_Team_False()
    {
        Assert.IsTrue(_state.AreAllies(1, 2));
        Assert.IsFalse(_state.AreAllies(1, 3));
    }

    [Test]
    public void AreAllies_Unknown_Player_Is_False_Not_Exception()
    {
        Assert.IsFalse(_state.AreAllies(1, 99));
        Assert.IsFalse(_state.AreAllies(99, 99));
    }

    [Test]
    public void AreEnemies_Compares_Teams_Of_Owners()
    {
        var mine = AddUnit(10, owner: 1);
        var ally = AddUnit(11, owner: 2);
        var foe = AddUnit(12, owner: 3);

        Assert.IsFalse(_state.AreEnemies(mine, ally));
        Assert.IsTrue(_state.AreEnemies(mine, foe));
    }

    [Test]
    public void AreEnemies_Neutral_Unit_Is_Enemy_Of_Everyone()
    {
        var mine = AddUnit(10, owner: 1);
        var neutral = AddUnit(11, owner: GameState.NoOwner);

        Assert.IsTrue(_state.AreEnemies(mine, neutral));
    }

    [Test]
    public void ReadOnly_View_Team_Queries_Match_Concrete_Ones()
    {
        IReadOnlyGameState ro = _state;
        var mine = AddUnit(10, owner: 1);
        var foe = AddUnit(12, owner: 3);

        Assert.AreEqual(0, ro.GetTeam<UnitState>(mine));
        Assert.IsTrue(ro.AreEnemies(mine, foe));
        Assert.IsTrue(ro.AreAllies(1, 2));
    }

    #endregion

    #region Players

    [Test]
    public void GetPlayer_Unknown_Throws_And_HasPlayer_Reports_False()
    {
        Assert.IsTrue(_state.HasPlayer(1));
        Assert.IsFalse(_state.HasPlayer(99));
        Assert.Throws<KeyNotFoundException>(() => _state.GetPlayer(99));
    }

    #endregion

    #region Entities

    [Test]
    public void GetEntity_Returns_Entity_Of_Requested_Type()
    {
        var unit = AddUnit(10, owner: 1);
        Assert.AreSame(unit, _state.GetEntity<UnitState>(10));
        Assert.AreSame(unit, _state.GetEntity<EntityState>(10)); // base type works too
    }

    [Test]
    public void GetEntity_Missing_Id_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => _state.GetEntity<UnitState>(404));
    }

    [Test]
    public void GetEntity_Wrong_Type_Throws()
    {
        AddUnit(10, owner: 1);
        Assert.Throws<KeyNotFoundException>(() => _state.GetEntity<DummyEntity>(10));
    }

    [Test]
    public void TryGetEntity_Handles_Hit_Miss_And_Wrong_Type()
    {
        var unit = AddUnit(10, owner: 1);

        Assert.IsTrue(_state.TryGetEntity<UnitState>(10, out var found));
        Assert.AreSame(unit, found);

        Assert.IsFalse(_state.TryGetEntity<UnitState>(404, out var missing));
        Assert.IsNull(missing);

        Assert.IsFalse(_state.TryGetEntity<DummyEntity>(10, out var wrong));
        Assert.IsNull(wrong);
    }

    [Test]
    public void ReadOnly_View_Entity_Lookups_Behave_Like_Concrete_Ones()
    {
        IReadOnlyGameState ro = _state;
        var unit = AddUnit(10, owner: 1);

        Assert.AreSame(unit, ro.GetEntity<IReadOnlyUnitState>(10));
        Assert.IsTrue(ro.TryGetEntity<IReadOnlyUnitState>(10, out var found));
        Assert.AreSame(unit, found);
        Assert.IsFalse(ro.TryGetEntity<IReadOnlyUnitState>(404, out _));
        Assert.Throws<KeyNotFoundException>(() => ro.GetEntity<IReadOnlyUnitState>(404));
    }

    #endregion

    #region Tiles

    [Test]
    public void ReadOnly_TryGetTile_Finds_Existing_And_Rejects_Missing()
    {
        var coord = new HexCoord(1, 1);
        _state.Tiles[coord] = new TileState(coord, TerrainType.land);
        IReadOnlyGameState ro = _state;

        Assert.IsTrue(ro.TryGetTile(coord, out var tile));
        Assert.AreEqual(coord, tile.Position);
        Assert.IsFalse(ro.TryGetTile(new HexCoord(9, 9), out var none));
        Assert.IsNull(none);
    }

    #endregion

    #region Turn order

    [Test]
    public void CurrentUnitId_Is_Front_Of_Queue_Without_Dequeuing()
    {
        _state.UnitQueue.Enqueue(7);
        _state.UnitQueue.Enqueue(8);

        Assert.AreEqual(7, _state.CurrentUnitId);
        Assert.AreEqual(7, _state.CurrentUnitId);
        Assert.AreEqual(2, _state.UnitQueue.Count);
    }

    #endregion
}