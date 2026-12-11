using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class MovementSystemTests : TestBase
{
    private GameState state;
    private UnitState testUnit;
    private HexCoord unitStartPosition;

    [SetUp]
    public void SetUp()
    {
        state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddPlayer(playerId: 1)
            .Build();

        testUnit = state.GetEntity<UnitState>(1);
        unitStartPosition = testUnit.Position;
    }

    private List<HexCoord> GetStandardValidPath() => new()
    {
        unitStartPosition,
        new(1, 0),
        new(2, 0)
    };

    [Test]
    public void MoveUnit_Fails_When_Unit_Not_Found()
    {
        var action = new MoveUnitAction(1, 999, new List<HexCoord>());
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<UnitNotFoundError>(rejected.Error);
        
        var error = rejected.Error as UnitNotFoundError;
        Assert.IsNotNull(error);
        Assert.AreEqual(999, error.UnitId);
    }

    [Test]
    public void MoveUnit_Fails_When_Path_Is_Empty()
    {
        var action = new MoveUnitAction(1, testUnit.Id, new List<HexCoord>());
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<EmptyPathError>(rejected.Error);
    }

    [Test]
    public void MoveUnit_Fails_When_Path_Does_Not_Start_At_Unit()
    {
        var wrongPath = new List<HexCoord> { unitStartPosition + new HexCoord(1, 1), new(2, 2) };
        var action = new MoveUnitAction(1, testUnit.Id, wrongPath);
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        var error = rejected.Error as PathDoesNotStartAtUnitError;
        Assert.IsNotNull(error);
        Assert.AreEqual(unitStartPosition, error.UnitPosition);
    }

    [Test]
    public void MoveUnit_Succeeds_When_Path_Is_Valid()
    {
        testUnit.Stamina = 100;
        var validPath = GetStandardValidPath();
        
        var action = new MoveUnitAction(1, testUnit.Id, validPath);
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Accepted>(
            result,
            $"Movement failed with error: {(result as GameResult.Rejected)?.Error.GetType().Name}"
        );
        var accepted = (GameResult.Accepted)result;

        var moveEvent = accepted.AllEvents().OfType<UnitMovedEvent>().FirstOrDefault();
        Assert.IsNotNull(moveEvent);
        Assert.AreEqual(unitStartPosition, moveEvent.Path[0]);
        Assert.AreEqual(validPath[^1], moveEvent.Path[^1]);
        Assert.AreEqual(2, moveEvent.StaminaCost, "Two steps on edges of cost 1.");
        Assert.AreEqual(1, accepted.Beats.Count);
        Assert.AreEqual(1, accepted.Beats[0].Events.Count);
    }

    [Test]
    public void Applying_UnitMovedEvent_Spends_Its_Stamina_Cost()
    {
        testUnit.Stamina = 10;
        var path = GetStandardValidPath();

        GameEventApplier.Apply(state, new UnitMovedEvent(testUnit.Id, path, staminaCost: 2));

        Assert.AreEqual(8, testUnit.Stamina);
        Assert.AreEqual(path[^1], testUnit.Position);
    }

    [Test]
    public void MoveUnit_Fails_When_Path_Is_Valid_But_No_Stamina()
    {
        testUnit.Stamina = 0;
        var action = new MoveUnitAction(1, testUnit.Id, GetStandardValidPath());
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<NoStaminaLeftError>(rejected.Error);
    }

    [Test]
    public void MoveUnit_Fails_When_Path_Is_Blocked_By_Another_Unit()
    {
        GameEventApplier.Apply(state, new UnitSpawnedEvent(2, 2, "test", new(1, 0)));

        var action = new MoveUnitAction(1, testUnit.Id, GetStandardValidPath());
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<PathBlockedError>(rejected.Error);
    }

    [Test]
    public void MoveUnit_Fails_When_Path_Is_Unconnected()
    {
        var invalidPath = new List<HexCoord> { unitStartPosition, new(3, 0) };
        var action = new MoveUnitAction(1, testUnit.Id, invalidPath);
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<UnconnectedPathError>(rejected.Error);
    }

    [Test]
    public void MoveUnit_Fails_When_Path_Goes_Out_Of_Bounds()
    {
        var outOfBoundsPath = new List<HexCoord> { unitStartPosition, new(99, 99) };
        var action = new MoveUnitAction(1, testUnit.Id, outOfBoundsPath);
        var result = MovementSystem.MoveUnit(state, action);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<PathOutOfBoundsError>(rejected.Error);
    }
}
