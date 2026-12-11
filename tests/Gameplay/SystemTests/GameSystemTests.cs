using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class GameSystemTests : TestBase
{
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // Queue order: unit 1 (P1), unit 2 (P2). It is P1's turn.
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(3, 0), unitId: 2)
            .Build();
        _state.CurrentPlayerId = 1;
    }

    private static MoveUnitAction Move(int player, int unit, params HexCoord[] path) =>
        new(player, unit, path);

    private static GameError ErrorOf(GameResult result)
    {
        Assert.IsInstanceOf<GameResult.Rejected>(result);
        return ((GameResult.Rejected)result).Error;
    }

    [Test]
    public void Decide_Rejects_Unknown_Player()
    {
        var result = GameSystem.Decide(_state, new EndTurnAction(PlayerId: 99));

        Assert.IsInstanceOf<UnexpectedError>(ErrorOf(result));
    }

    [Test]
    public void Decide_Rejects_Player_Who_Is_Not_Current()
    {
        var result = GameSystem.Decide(_state, new EndTurnAction(PlayerId: 2));

        var error = (PlayerOutOfTurnError)ErrorOf(result);
        Assert.AreEqual(2, error.AttempterPlayerId);
        Assert.AreEqual(1, error.CurrentPlayerId);
    }

    [Test]
    public void Decide_Rejects_UnitAction_For_Unit_Whose_Turn_It_Is_Not()
    {
        // P1 is current, but the front of the queue is unit 1, not unit 2.
        var result = GameSystem.Decide(_state, Move(1, 2, new HexCoord(3, 0)));

        var error = (NotThisUnitsTurnError)ErrorOf(result);
        Assert.AreEqual(2, error.AttemptedUnit);
        Assert.AreEqual(1, error.CurrentTurnUnit);
    }

    [Test]
    public void Decide_Rejects_UnitAction_When_Queue_Is_Empty()
    {
        _state.UnitQueue.Clear();

        var result = GameSystem.Decide(_state, Move(1, 1, new HexCoord(0, 0)));

        Assert.IsInstanceOf<QueueIsEmptyError>(ErrorOf(result));
    }

    [Test]
    public void Decide_Does_Not_Apply_Queue_Check_To_NonUnit_Actions()
    {
        _state.UnitQueue.Clear();

        var result = GameSystem.Decide(_state, new SpawnUnitAction(1, "test", new HexCoord(1, 1)));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
    }

    [Test]
    public void Decide_Delegates_Valid_Action_To_Its_System_And_Does_Not_Mutate_State()
    {
        var unit = _state.GetEntity<UnitState>(1);
        var path = new[] { new HexCoord(0, 0), new HexCoord(1, 0) };

        var result = GameSystem.Decide(_state, Move(1, 1, path));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
        var moved = ((GameResult.Accepted)result).AllEvents().OfType<UnitMovedEvent>().Single();
        Assert.AreEqual(new HexCoord(1, 0), moved.Destination);

        // Pure: deciding must not change anything until the event is applied.
        Assert.AreEqual(new HexCoord(0, 0), unit.Position);
        Assert.AreEqual(10, unit.Stamina);
        CollectionAssert.Contains(_state.Tiles[new HexCoord(0, 0)].EntityOccupiersIDs, 1);
    }
}
