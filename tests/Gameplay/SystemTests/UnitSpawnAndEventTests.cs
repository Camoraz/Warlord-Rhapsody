using System;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// Spawn validation, the unit event handlers, and GameEventApplier dispatch.
/// </summary>
public class UnitSpawnAndEventTests : TestBase
{
    private sealed record UnknownEvent : GameEvent;

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(3, 0), unitId: 2)
            .Build();
    }

    // ---------- UnitSystem.Spawn validation ----------

    [Test]
    public void SpawnUnit_Fails_When_Tile_Is_Occupied()
    {
        var result = UnitSystem.SpawnUnit(_state, new SpawnUnitAction(1, "test", new HexCoord(0, 0)));

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        Assert.IsInstanceOf<TileOccupiedError>(((GameResult.Rejected)result).Error);
    }

    [Test]
    public void SpawnUnit_Fails_When_Definition_Is_Unknown()
    {
        var result = UnitSystem.SpawnUnit(_state, new SpawnUnitAction(1, "ghost", new HexCoord(1, 1)));

        var error = (UnitDefinitionNotFoundError)((GameResult.Rejected)result).Error;
        Assert.AreEqual("ghost", error.DefinitionId);
    }

    [Test]
    public void SpawnUnit_Uses_Next_Entity_Id_And_Does_Not_Consume_It()
    {
        int expectedId = _state.NextEntityId;

        var result = UnitSystem.SpawnUnit(_state, new SpawnUnitAction(1, "test", new HexCoord(1, 1)));

        var spawned = ((GameResult.Accepted)result).AllEvents().OfType<UnitSpawnedEvent>().Single();
        Assert.AreEqual(expectedId, spawned.UnitId);
        Assert.AreEqual(expectedId, _state.NextEntityId); // only applying the event consumes the id
    }

    // ---------- UnitEventHandler: spawn ----------

    [Test]
    public void Applying_Spawn_Advances_NextEntityId_Past_The_Spawned_Id()
    {
        UnitEventHandler.Apply(_state, new UnitSpawnedEvent(1, 50, "test", new HexCoord(1, 1)));

        Assert.AreEqual(51, _state.NextEntityId);
    }

    [Test]
    public void Applying_Spawn_With_Lower_Id_Never_Moves_NextEntityId_Backwards()
    {
        UnitEventHandler.Apply(_state, new UnitSpawnedEvent(1, 50, "test", new HexCoord(1, 1)));
        UnitEventHandler.Apply(_state, new UnitSpawnedEvent(1, 10, "test", new HexCoord(2, 2)));

        Assert.AreEqual(51, _state.NextEntityId);
    }

    [Test]
    public void Applying_Spawn_With_Duplicate_Id_Throws_And_Leaves_State_Untouched()
    {
        int queueBefore = _state.UnitQueue.Count;

        Assert.Throws<InvalidOperationException>(() =>
            UnitEventHandler.Apply(_state, new UnitSpawnedEvent(1, 1, "test", new HexCoord(2, 2))));

        Assert.AreEqual(queueBefore, _state.UnitQueue.Count);
        Assert.AreEqual(new HexCoord(0, 0), _state.GetEntity<UnitState>(1).Position);
        Assert.IsEmpty(_state.Tiles[new HexCoord(2, 2)].EntityOccupiersIDs);
    }

    // ---------- UnitEventHandler: damage ----------

    [Test]
    public void Applying_Damage_Reduces_Target_Health()
    {
        UnitEventHandler.Apply(_state, new UnitDamagedEvent(SourceUnitId: 1, TargetUnitId: 2, DamageAmount: 30));

        Assert.AreEqual(70, _state.GetEntity<UnitState>(2).Health);
        Assert.AreEqual(100, _state.GetEntity<UnitState>(1).Health);
    }

    [Test]
    public void Applying_Damage_To_Missing_Target_Is_Ignored()
    {
        Assert.DoesNotThrow(() =>
            UnitEventHandler.Apply(_state, new UnitDamagedEvent(1, 999, 30)));
    }

    // ---------- MovementEventHandler ----------

    [Test]
    public void Applying_Move_Updates_Position_Tiles_Stamina_And_Remaining_Moves()
    {
        var unit = _state.GetEntity<UnitState>(1);
        var path = new[] { new HexCoord(0, 0), new HexCoord(1, 0), new HexCoord(2, 0) };

        MovementEventHandler.Apply(_state, new UnitMovedEvent(1, path, staminaCost: 2));

        Assert.AreEqual(new HexCoord(2, 0), unit.Position);
        Assert.AreEqual(8, unit.Stamina);
        Assert.AreEqual(3, unit.RemainingMoves); // moveCap 5 - 2 steps
        Assert.IsEmpty(_state.Tiles[new HexCoord(0, 0)].EntityOccupiersIDs);
        CollectionAssert.Contains(_state.Tiles[new HexCoord(2, 0)].EntityOccupiersIDs, 1);
    }

    // ---------- GameEventApplier ----------

    [Test]
    public void Applier_Dispatches_Every_Event_Type()
    {
        GameEventApplier.Apply(_state, new UnitSpawnedEvent(1, 3, "test", new HexCoord(1, 1)));
        Assert.IsTrue(_state.Entities.ContainsKey(3));

        GameEventApplier.Apply(_state, new UnitDamagedEvent(1, 3, 10));
        Assert.AreEqual(90, _state.GetEntity<UnitState>(3).Health);

        GameEventApplier.Apply(_state, new UnitMovedEvent(3, new[] { new HexCoord(1, 1), new HexCoord(1, 2) }, 1));
        Assert.AreEqual(new HexCoord(1, 2), _state.GetEntity<UnitState>(3).Position);

        GameEventApplier.Apply(_state, new TurnEndedEvent(
            nextPlayerId: 2, newTurn: 7, unitQueue: new[] { 2, 1 }, endRound: false,
            nextUnitStamina: 4, nextUnitRemainingMoves: 3));
        Assert.AreEqual(7, _state.CurrentTurn);
        Assert.AreEqual(2, _state.CurrentPlayerId);
        Assert.AreEqual(2, _state.CurrentUnitId);
        Assert.AreEqual(4, _state.GetEntity<UnitState>(2).Stamina);
        Assert.AreEqual(3, _state.GetEntity<UnitState>(2).RemainingMoves);
    }

    [Test]
    public void Applier_Throws_For_Event_Without_Handler()
    {
        Assert.Throws<InvalidOperationException>(() => GameEventApplier.Apply(_state, new UnknownEvent()));
    }
}
