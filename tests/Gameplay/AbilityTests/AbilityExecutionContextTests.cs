using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class AbilityExecutionContextTests : TestBase
{
    private sealed class NoRangeStep : AbilityStep { }

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .Build();
    }

    // ---------- Client-supplied keys: Try* never throws ----------

    [Test]
    public void TryGetUnit_And_TryGetTile_Report_Hits_Updates_And_Misses()
    {
        var ctx = new AbilityExecutionContext(1, 1);
        ctx.SetUnit("u", 7);
        ctx.SetTile("t", new HexCoord(2, 1));

        Assert.IsTrue(ctx.TryGetUnit("u", out int unit));
        Assert.AreEqual(7, unit);
        Assert.IsTrue(ctx.TryGetTile("t", out var tile));
        Assert.AreEqual(new HexCoord(2, 1), tile);

        ctx.SetUnit("u", 8);
        Assert.IsTrue(ctx.TryGetUnit("u", out int updated));
        Assert.AreEqual(8, updated);

        Assert.IsFalse(ctx.TryGetUnit("nope", out _));
        Assert.IsFalse(ctx.TryGetTile("nope", out _));
    }

    // ---------- Definition-guaranteed keys: Get* throws ----------

    [Test]
    public void Get_Missing_Keys_Throw_KeyNotFound()
    {
        var ctx = new AbilityExecutionContext(_state, 1, 1, null, null, null);

        Assert.Throws<KeyNotFoundException>(() => ctx.GetUnit("missing"));
        Assert.Throws<KeyNotFoundException>(() => ctx.GetTile("missing"));
        Assert.Throws<KeyNotFoundException>(() => ctx.GetRangeConstraint("missing"));
    }

    // ---------- Construction ----------

    [Test]
    public void Constructor_Copies_Units_And_Tiles()
    {
        var units = new Dictionary<string, int> { ["a"] = 1 };
        var tiles = new Dictionary<string, HexCoord> { ["b"] = new HexCoord(1, 1) };

        var ctx = new AbilityExecutionContext(_state, 1, 1, units, tiles, null);
        units["late"] = 2;
        tiles["late"] = new HexCoord(2, 2);

        Assert.AreEqual(1, ctx.GetUnit("a"));
        Assert.AreEqual(new HexCoord(1, 1), ctx.GetTile("b"));
        Assert.IsFalse(ctx.TryGetUnit("late", out _));
        Assert.IsFalse(ctx.TryGetTile("late", out _));
    }

    // ---------- Range constraints ----------

    [Test]
    public void Only_Steps_With_A_Range_Constraint_Are_Registered_Under_Their_Output_Key()
    {
        var steps = new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 2) },
            new SelectTileStep { outputKey = "spawnAt", range = new RangeDefinition(0, 4) },
            new NoRangeStep { outputKey = "plain" },
        };

        var ctx = new AbilityExecutionContext(_state, 1, 1, null, null, steps);

        Assert.AreEqual(2, ctx.GetRangeConstraint("targetUnit").MaxRange);
        Assert.AreEqual(4, ctx.GetRangeConstraint("spawnAt").MaxRange);
        Assert.Throws<KeyNotFoundException>(() => ctx.GetRangeConstraint("plain"));
        Assert.Throws<KeyNotFoundException>(() => ctx.GetRangeConstraint("targetTile"));
    }

    // ---------- Entity id allocation ----------

    [Test]
    public void AllocateEntityId_Starts_At_State_Counter_Increments_And_Leaves_State_Alone()
    {
        int start = _state.NextEntityId;
        var ctx = new AbilityExecutionContext(_state, 1, 1, null, null, null);

        Assert.AreEqual(start, ctx.AllocateEntityId());
        Assert.AreEqual(start + 1, ctx.AllocateEntityId());
        Assert.AreEqual(start, _state.NextEntityId);
    }

    [Test]
    public void AllocateEntityId_Without_State_Starts_At_Zero()
    {
        var ctx = new AbilityExecutionContext(1, 1);

        Assert.AreEqual(0, ctx.AllocateEntityId());
    }
}
