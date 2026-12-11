using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// Complements MovementSystemTests: ownership, the movement/stamina budget rules,
/// and the reachable-area map (Build / ReconstructPath) used by the UI previews.
/// Scenario units have: stamina 10, moveCap 5, moveCost 0, edge cost 1 => 1 stamina per step.
/// </summary>
public class MovementBudgetAndPathfindingTests : TestBase
{
    private static readonly HexCoord Origin = new(0, 0);

    private GameState _state;
    private UnitState _unit;

    [SetUp]
    public void SetUp()
    {
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddUnit("test", playerId: 1, position: Origin, unitId: 1)
            .Build();
        _unit = _state.GetEntity<UnitState>(1);
    }

    private static MoveUnitAction Line(int player, int unit, int length) =>
        new(player, unit, Enumerable.Range(0, length + 1).Select(i => new HexCoord(i, 0)));

    private static GameError ErrorOf(GameResult result)
    {
        Assert.IsInstanceOf<GameResult.Rejected>(result);
        return ((GameResult.Rejected)result).Error;
    }

    // ---------- MoveUnit: ownership and budget ----------

    [Test]
    public void MoveUnit_Rejects_Unit_Owned_By_Another_Player()
    {
        var error = (NotYourUnitError)ErrorOf(MovementSystem.MoveUnit(_state, Line(player: 2, unit: 1, length: 1)));

        Assert.AreEqual(2, error.AttempterPlayerId);
        Assert.AreEqual(1, error.UnitOwnerId);
    }

    [Test]
    public void MoveUnit_Rejects_Path_Longer_Than_Remaining_Moves()
    {
        _unit.RemainingMoves = 1;

        var error = (NotEnoughMovementError)ErrorOf(MovementSystem.MoveUnit(_state, Line(1, 1, length: 2)));

        Assert.AreEqual(2, error.Required);
        Assert.AreEqual(1, error.Available);
    }

    [Test]
    public void MoveUnit_Allows_Path_Exactly_As_Long_As_Remaining_Moves()
    {
        _unit.RemainingMoves = 2;

        Assert.IsInstanceOf<GameResult.Accepted>(MovementSystem.MoveUnit(_state, Line(1, 1, length: 2)));
    }

    [Test]
    public void MoveUnit_Cost_Is_Edge_Cost_Plus_Unit_Move_Cost_Per_Step()
    {
        _unit.Definition.moveCost = 2; // 1 (edge) + 2 = 3 per step

        var result = MovementSystem.MoveUnit(_state, Line(1, 1, length: 2));

        var moved = ((GameResult.Accepted)result).AllEvents().OfType<UnitMovedEvent>().Single();
        Assert.AreEqual(6, moved.StaminaCost);
    }

    [Test]
    public void MoveUnit_Last_Step_May_Overspend_Stamina_But_Next_Step_Is_Rejected()
    {
        // Rule: a step is allowed while stamina is left *before* it, and its full cost is paid.
        _unit.Definition.moveCost = 2; // 3 per step
        _unit.Stamina = 1;

        var oneStep = MovementSystem.MoveUnit(_state, Line(1, 1, length: 1));
        var moved = ((GameResult.Accepted)oneStep).AllEvents().OfType<UnitMovedEvent>().Single();
        Assert.AreEqual(3, moved.StaminaCost); // more than the 1 stamina the unit had

        var twoSteps = MovementSystem.MoveUnit(_state, Line(1, 1, length: 2));
        var error = (NoStaminaLeftError)ErrorOf(twoSteps);
        Assert.AreEqual(-2, error.StaminaLeft);
    }

    // ---------- Build: reachable area ----------

    [Test]
    public void Build_Always_Contains_Start_With_Zero_Cost()
    {
        var map = MovementSystem.Build(_state, _unit, Origin);

        Assert.IsTrue(map.Has(Origin));
        Assert.AreEqual(0, map.Get(Origin).Cost);
        Assert.AreEqual(0, map.Get(Origin).Steps);
        Assert.AreEqual(Origin, map.Get(Origin).CameFrom);
    }

    [Test]
    public void Build_Is_Limited_By_Remaining_Moves()
    {
        _unit.RemainingMoves = 2;

        var map = MovementSystem.Build(_state, _unit, Origin);

        Assert.AreEqual(19, map.Nodes.Count); // hexagon of radius 2
        Assert.IsTrue(map.Nodes.Keys.All(c => c.DistanceTo(Origin) <= 2));
    }

    [Test]
    public void Build_Is_Limited_By_Stamina()
    {
        _unit.Stamina = 2; // 1 per step => third step has no stamina left before it

        var map = MovementSystem.Build(_state, _unit, Origin);

        Assert.AreEqual(19, map.Nodes.Count);
        Assert.IsTrue(map.Nodes.Keys.All(c => c.DistanceTo(Origin) <= 2));
    }

    [Test]
    public void Build_Tracks_Cost_And_Steps_Per_Node()
    {
        _unit.RemainingMoves = 2;

        var map = MovementSystem.Build(_state, _unit, Origin);

        var far = new HexCoord(2, 0);
        Assert.AreEqual(2, map.Get(far).Steps);
        Assert.AreEqual(2, map.Get(far).Cost);
    }

    [Test]
    public void Build_Does_Not_Enter_Occupied_Tiles()
    {
        // Units on five of the six neighbours; only (1,0) is free.
        var ring = new[] { new HexCoord(1, -1), new HexCoord(0, -1), new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1) };
        int id = 100;
        foreach (var pos in ring)
            _state.Tiles[pos].MutableOccupiers.Add(id++);
        _unit.RemainingMoves = 1;

        var map = MovementSystem.Build(_state, _unit, Origin);

        CollectionAssert.AreEquivalent(new[] { Origin, new HexCoord(1, 0) }, map.Nodes.Keys);
    }

    [Test]
    public void Build_Does_Not_Leave_The_Map()
    {
        var corner = new HexCoord(5, 0); // edge of a radius-5 map
        var map = MovementSystem.Build(_state, _unit, corner);

        Assert.IsTrue(map.Nodes.Keys.All(c => _state.Tiles.ContainsKey(c)));
    }

    // ---------- ReconstructPath ----------

    [Test]
    public void ReconstructPath_Returns_Null_For_Unreachable_Target()
    {
        _unit.RemainingMoves = 1;
        var map = MovementSystem.Build(_state, _unit, Origin);

        Assert.IsNull(MovementSystem.ReconstructPath(map, new HexCoord(3, 0)));
    }

    [Test]
    public void ReconstructPath_To_Start_Is_Just_Start()
    {
        var map = MovementSystem.Build(_state, _unit, Origin);

        CollectionAssert.AreEqual(new[] { Origin }, MovementSystem.ReconstructPath(map, Origin));
    }

    [Test]
    public void ReconstructPath_Is_Ordered_Start_To_Target_And_Contiguous()
    {
        var map = MovementSystem.Build(_state, _unit, Origin);
        var target = new HexCoord(2, -1);

        var path = MovementSystem.ReconstructPath(map, target);

        Assert.AreEqual(Origin, path.First());
        Assert.AreEqual(target, path.Last());
        Assert.AreEqual(3, path.Count); // 2 steps
        for (int i = 1; i < path.Count; i++)
            Assert.AreEqual(1, path[i - 1].DistanceTo(path[i]));
    }

    [Test]
    public void ReconstructPath_Result_Is_Accepted_By_MoveUnit()
    {
        // The preview (Build) and the authority (MoveUnit) must agree.
        var map = MovementSystem.Build(_state, _unit, Origin);
        var path = MovementSystem.ReconstructPath(map, new HexCoord(2, 1));

        var result = MovementSystem.MoveUnit(_state, new MoveUnitAction(1, 1, path));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
    }
}
