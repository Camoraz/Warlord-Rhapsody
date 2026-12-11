using System;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// Applying UnitDiedEvent / MatchEndedEvent, and what dead units mean for the systems that read the state.
/// </summary>
public class UnitDeathEventTests : TestBase
{
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // Queue: 1 (P1) -> 2 (P2) -> 3 (P1). It is P1's turn.
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .WithQueue(1, 2, 3)
            .AddPlayer(1)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(3, 0), unitId: 2)
            .AddUnit("test", playerId: 1, position: new(2, 0), unitId: 3)
            .Build();
        _state.CurrentPlayerId = 1;
    }

    private static UnitDiedEvent Died(int unitId, int owner, HexCoord at, int killer = 1) =>
        new(unitId, owner, at, killer);

    // ---------- damage handler ----------

    [Test]
    public void Lethal_Damage_Clamps_Health_At_Zero_And_Does_Not_Throw()
    {
        Assert.DoesNotThrow(() =>
            UnitEventHandler.Apply(_state, new UnitDamagedEvent(1, 2, 250)));

        // Removal is the died event's job, not the damage event's.
        Assert.AreEqual(0, _state.GetEntity<UnitState>(2).Health);
        Assert.IsTrue(_state.Entities.ContainsKey(2));
    }

    // ---------- died handler ----------

    [Test]
    public void Died_Removes_The_Unit_From_Entities_Tile_And_Queue()
    {
        UnitEventHandler.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        Assert.IsFalse(_state.Entities.ContainsKey(2));
        Assert.IsEmpty(_state.Tiles[new HexCoord(3, 0)].EntityOccupiersIDs);
        CollectionAssert.AreEqual(new[] { 1, 3 }, _state.UnitQueue);
    }

    [Test]
    public void Died_Leaves_Other_Units_Untouched()
    {
        UnitEventHandler.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        Assert.AreEqual(2, _state.Entities.Count);
        Assert.AreEqual(100, _state.GetEntity<UnitState>(1).Health);
        CollectionAssert.Contains(_state.Tiles[new HexCoord(0, 0)].EntityOccupiersIDs, 1);
        CollectionAssert.Contains(_state.Tiles[new HexCoord(2, 0)].EntityOccupiersIDs, 3);
    }

    [Test]
    public void Died_Unit_At_The_Front_Of_The_Queue_Passes_The_Front_On()
    {
        UnitEventHandler.Apply(_state, Died(1, 1, new HexCoord(0, 0)));

        CollectionAssert.AreEqual(new[] { 2, 3 }, _state.UnitQueue);
        Assert.AreEqual(2, _state.CurrentUnitId);
    }

    [Test]
    public void Died_For_An_Unknown_Unit_Throws_And_Changes_Nothing()
    {
        Assert.Throws<InvalidOperationException>(() =>
            UnitEventHandler.Apply(_state, Died(999, 2, new HexCoord(1, 1))));

        Assert.AreEqual(3, _state.Entities.Count);
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, _state.UnitQueue);
    }

    [Test]
    public void Died_Twice_Throws_The_Second_Time()
    {
        UnitEventHandler.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        Assert.Throws<InvalidOperationException>(() =>
            UnitEventHandler.Apply(_state, Died(2, 2, new HexCoord(3, 0))));
    }

    // ---------- applier ----------

    [Test]
    public void Applier_Dispatches_UnitDiedEvent()
    {
        GameEventApplier.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        Assert.IsFalse(_state.Entities.ContainsKey(2));
    }

    [Test]
    public void Applier_Accepts_MatchEndedEvent_Without_Changing_The_State()
    {
        Assert.DoesNotThrow(() => GameEventApplier.Apply(_state, new MatchEndedEvent(0)));

        Assert.AreEqual(3, _state.Entities.Count);
        Assert.AreEqual(1, _state.CurrentPlayerId);
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, _state.UnitQueue);
    }

    // ---------- what the other systems see ----------

    [Test]
    public void The_Tile_Of_A_Dead_Unit_Can_Be_Spawned_On_Again()
    {
        GameEventApplier.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        var result = UnitSystem.SpawnUnit(_state, new SpawnUnitAction(2, "test", new HexCoord(3, 0)));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
    }

    [Test]
    public void A_Dead_Unit_Cannot_Be_Moved()
    {
        GameEventApplier.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        var result = MovementSystem.MoveUnit(_state,
            new MoveUnitAction(2, 2, new[] { new HexCoord(3, 0), new HexCoord(3, 1) }));

        Assert.IsInstanceOf<UnitNotFoundError>(((GameResult.Rejected)result).Error);
    }

    [Test]
    public void EndTurn_Skips_A_Unit_Killed_Mid_Queue()
    {
        // Unit 1 (P1) acts, kills unit 2 (P2), then ends its turn: unit 3 (P1) is next.
        GameEventApplier.Apply(_state, Died(2, 2, new HexCoord(3, 0)));

        var result = TurnSystem.EndTurn(_state, new EndTurnAction(1));

        var turn = ((GameResult.Accepted)result).AllEvents().OfType<TurnEndedEvent>().Single();
        Assert.AreEqual(1, turn.NextPlayerId);
        CollectionAssert.AreEqual(new[] { 3 }, turn.UnitQueue);
    }

    [Test]
    public void New_Round_Is_Built_Without_Dead_Units()
    {
        GameEventApplier.Apply(_state, Died(2, 2, new HexCoord(3, 0)));
        GameEventApplier.Apply(_state, Died(3, 1, new HexCoord(2, 0), killer: 2));

        // Only unit 1 is left: ending its turn wraps straight into a new round with just that unit.
        var result = TurnSystem.EndTurn(_state, new EndTurnAction(1));

        var turn = ((GameResult.Accepted)result).AllEvents().OfType<TurnEndedEvent>().Single();
        Assert.IsTrue(turn.EndRound);
        CollectionAssert.AreEqual(new[] { 1 }, turn.UnitQueue);
    }
}
