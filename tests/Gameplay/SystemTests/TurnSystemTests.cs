using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class TurnSystemTests : TestBase
{
    private GameState state;

    [SetUp]
    public void SetUp()
    {
        state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .WithTurn(1)
            .WithQueue(102, 103, 101) // Fast (P2) -> Medium (P1) -> Slow (P1)
            .AddUnit("slow_unit", playerId: 1, position: new(0, 0), unitId: 101, speed: 2)
            .AddUnit("fast_unit", playerId: 2, position: new(1, 0), unitId: 102, speed: 10)
            .AddUnit("medium_unit", playerId: 1, position: new(2, 0), unitId: 103, speed: 5)
            .Build();
    }

    [Test]
    public void EndTurn_Advances_To_Next_Unit_In_Queue()
    {
        var result = TurnSystem.EndTurn(state, new EndTurnAction(PlayerId: 2));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
        var accepted = (GameResult.Accepted)result;
        var turnEvent = accepted.AllEvents().OfType<TurnEndedEvent>().FirstOrDefault();
        
        Assert.IsNotNull(turnEvent);
        Assert.AreEqual(1, turnEvent.NextPlayerId);
        Assert.AreEqual(1, turnEvent.NewTurn);
        Assert.IsFalse(turnEvent.EndRound);
        CollectionAssert.AreEqual(new[] { 103, 101 }, turnEvent.UnitQueue);
    }

    [Test]
    public void EndTurn_Wraps_Round_And_Resorts_Queue_By_Speed()
    {
        // Rebuild or configure scenario for single-item queue test
        state.UnitQueue = new System.Collections.Generic.Queue<int>(new[] { 101 });
        state.CurrentTurn = 1;

        var result = TurnSystem.EndTurn(state, new EndTurnAction(PlayerId: 1));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
        var accepted = (GameResult.Accepted)result;
        var turnEvent = accepted.AllEvents().OfType<TurnEndedEvent>().FirstOrDefault();
        
        Assert.IsNotNull(turnEvent);
        Assert.AreEqual(2, turnEvent.NewTurn);
        Assert.IsTrue(turnEvent.EndRound);
        CollectionAssert.AreEqual(new[] { 102, 103, 101 }, turnEvent.UnitQueue);
    }

    [Test]
    public void EndTurn_Wraps_Round_Resorts_Queue_By_Speed_And_Breaks_Ties_By_Id()
    {
        var stateWithTies = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .WithTurn(1)
            .WithQueue(101) 
            .AddUnit("medium_unit", playerId: 1, position: new(0, 0), unitId: 102, speed: 5)
            .AddUnit("medium_unit", playerId: 1, position: new(1, 0), unitId: 101, speed: 5)
            .Build();

        // Act: End the turn to force the queue to resort for the next round
        var result = TurnSystem.EndTurn(stateWithTies, new EndTurnAction(PlayerId: 1));

        // Assert
        Assert.IsInstanceOf<GameResult.Accepted>(result);
        var accepted = (GameResult.Accepted)result;
        
        var turnEvent = accepted.AllEvents().OfType<TurnEndedEvent>().FirstOrDefault();
        Assert.IsNotNull(turnEvent);
        Assert.IsTrue(turnEvent.EndRound);

        // Verify that because speeds are tied (5 == 5), 
        // it sorted them by ID in ascending order (101 comes before 102)
        CollectionAssert.AreEqual(new[] { 101, 102 }, turnEvent.UnitQueue);
    }

    [Test]
    public void EndTurn_Fails_When_Wrong_Player_Tries_To_End_Turn()
    {
        var result = TurnSystem.EndTurn(state, new EndTurnAction(PlayerId: 1));

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<PlayerOutOfTurnError>(rejected.Error);
    }

    [Test]
    public void EndTurn_Fails_When_Queue_Is_Completely_Empty()
    {
        var emptyState = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .Build();

        var result = TurnSystem.EndTurn(emptyState, new EndTurnAction(PlayerId: 1));

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<QueueIsEmptyError>(rejected.Error);
    }

    [Test]
    public void EndTurn_Automatically_Skips_Missing_Or_Dead_Units_In_Queue()
    {
        state.UnitQueue = new Queue<int>(new[] { 999, 101 });
        state.CurrentTurn = 1;

        // Act: Player 1 (owns unit 101) tries to end turn.
        // System should purge 999 and process 101.
        var result = TurnSystem.EndTurn(state, new EndTurnAction(PlayerId: 1));

        // Assert
        Assert.IsInstanceOf<GameResult.Accepted>(
            result,
            $"Turn end failed with error: {(result as GameResult.Rejected)?.Error.GetType().Name}"
        );
        var accepted = (GameResult.Accepted)result;

        var turnEvent = accepted.AllEvents().OfType<TurnEndedEvent>().FirstOrDefault();
        Assert.IsNotNull(turnEvent);
        CollectionAssert.DoesNotContain(turnEvent.UnitQueue, 999);
    }

    // Test definitions: totalStamina = 10, staminaRecovery = 5. Next unit after 102 is 103.

    [Test]
    public void EndTurn_Next_Unit_Recovers_Stamina()
    {
        state.GetEntity<UnitState>(103).Stamina = 2;

        var turnEvent = EndTurnOf(playerId: 2);

        Assert.AreEqual(7, turnEvent.NextUnitStamina);
    }

    [Test]
    public void EndTurn_Stamina_Recovery_Is_Capped_At_Max()
    {
        state.GetEntity<UnitState>(103).Stamina = 8;

        var turnEvent = EndTurnOf(playerId: 2);

        Assert.AreEqual(10, turnEvent.NextUnitStamina);
    }

    [Test]
    public void Applying_TurnEndedEvent_Sets_Next_Unit_Stamina()
    {
        var nextUnit = state.GetEntity<UnitState>(103);
        nextUnit.Stamina = 2;

        GameEventApplier.Apply(state, EndTurnOf(playerId: 2));

        Assert.AreEqual(7, nextUnit.Stamina);
    }

    private TurnEndedEvent EndTurnOf(int playerId)
    {
        var result = TurnSystem.EndTurn(state, new EndTurnAction(playerId));
        Assert.IsInstanceOf<GameResult.Accepted>(
            result,
            $"Turn end failed with error: {(result as GameResult.Rejected)?.Error.GetType().Name}"
        );
        var accepted = (GameResult.Accepted)result;
        return accepted.AllEvents().OfType<TurnEndedEvent>().Single();
    }
}