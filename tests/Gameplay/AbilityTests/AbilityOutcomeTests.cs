using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class AbilityOutcomeTests : TestBase
{
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // Caster: unit 1 at (0,0). Enemy: unit 2 at (1,0).
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(1, 0), unitId: 2)
            .Build();
    }

    private AbilityExecutionContext Context(
        int casterId = 1,
        Dictionary<string, int> units = null,
        Dictionary<string, HexCoord> tiles = null,
        AbilityStep step = null,
        AbilityStep[] steps = null)
    {
        var all = new List<AbilityStep>(steps ?? new AbilityStep[0]);
        if (step != null) all.Add(step);
        return new AbilityExecutionContext(_state, 1, casterId, units, tiles, all);
    }

    private static T ErrorOf<T>(GameResult result) where T : GameError
    {
        Assert.IsInstanceOf<GameResult.Rejected>(result);
        Assert.IsInstanceOf<T>(((GameResult.Rejected)result).Error);
        return (T)((GameResult.Rejected)result).Error;
    }

    private static IReadOnlyList<GameEvent> EventsOf(GameResult result)
    {
        Assert.IsInstanceOf<GameResult.Accepted>(result);
        return ((GameResult.Accepted)result).AllEvents().ToList();
    }

    // =====================  DamageOutcome  =====================

    private static DamageOutcome Damage(int amount = 30, string key = "targetUnit") =>
        new() { TargetUnitKey = key, attack = new AttackDefinition(amount, 0f) };

    [Test]
    public void Damage_Rejects_When_Target_Key_Is_Missing()
    {
        var error = ErrorOf<MissingAbilityTargetError>(Damage().Resolve(Context()));

        Assert.AreEqual("targetUnit", error.Key);
    }

    [Test]
    public void Damage_Rejects_When_Caster_Does_Not_Exist()
    {
        var ctx = Context(casterId: 999, units: new() { ["targetUnit"] = 2 },
                          step: new SelectEnemyStep { range = new RangeDefinition(0, 5) });

        Assert.AreEqual(999, ErrorOf<UnitNotFoundError>(Damage().Resolve(ctx)).UnitId);
    }

    [Test]
    public void Damage_Rejects_When_Target_Does_Not_Exist()
    {
        var ctx = Context(units: new() { ["targetUnit"] = 999 },
                          step: new SelectEnemyStep { range = new RangeDefinition(0, 5) });

        Assert.AreEqual(999, ErrorOf<UnitNotFoundError>(Damage().Resolve(ctx)).UnitId);
    }

    [Test]
    public void Damage_OutOfRange_Error_Reports_Positions_And_Range()
    {
        var ctx = Context(units: new() { ["targetUnit"] = 2 },
                          step: new SelectEnemyStep { range = new RangeDefinition(3, 5) });

        var error = ErrorOf<TargetOutOfRangeError>(Damage().Resolve(ctx));

        Assert.AreEqual(new HexCoord(0, 0), error.Origin);
        Assert.AreEqual(new HexCoord(1, 0), error.Target);
        Assert.AreEqual(3, error.MinRange);
        Assert.AreEqual(5, error.MaxRange);
    }

    [Test]
    public void Damage_Uses_Range_Of_The_Step_Matching_Its_Own_Key()
    {
        // Two selections: only "second" is in range of the damage outcome that reads "second".
        var ctx = Context(units: new() { ["first"] = 2, ["second"] = 2 },
                          steps: new AbilityStep[]
                          {
                              new SelectEnemyStep { outputKey = "first", range = new RangeDefinition(5, 6) },
                              new SelectEnemyStep { outputKey = "second", range = new RangeDefinition(0, 2) },
                          });

        Assert.IsInstanceOf<GameResult.Accepted>(Damage(key: "second").Resolve(ctx));
        Assert.IsInstanceOf<GameResult.Rejected>(Damage(key: "first").Resolve(ctx));
    }

    [Test]
    public void Damage_Without_Range_Step_Is_A_Configuration_Bug_And_Throws()
    {
        var ctx = Context(units: new() { ["targetUnit"] = 2 }); // no steps at all

        Assert.Throws<KeyNotFoundException>(() => Damage().Resolve(ctx));
    }

    [Test]
    public void Damage_Does_Not_Mutate_State()
    {
        var ctx = Context(units: new() { ["targetUnit"] = 2 },
                          step: new SelectEnemyStep { range = new RangeDefinition(0, 2) });

        Damage(40).Resolve(ctx);

        Assert.AreEqual(100, _state.GetEntity<UnitState>(2).Health);
    }

    // =====================  SpawnUnitOutcome  =====================

    private static SpawnUnitOutcome Spawn(string definitionId = "test", int playerId = 1, string key = "targetTile") =>
        new() { PlayerId = playerId, DefinitionId = definitionId, PositionTileKey = key };

    private AbilityExecutionContext SpawnContext(HexCoord tile, int min = 0, int max = 3, int casterId = 1) =>
        Context(casterId: casterId, tiles: new() { ["targetTile"] = tile },
                step: new SelectTileStep { range = new RangeDefinition(min, max) });

    [Test]
    public void Spawn_Rejects_When_Tile_Key_Is_Missing()
    {
        var error = ErrorOf<MissingAbilityTargetError>(Spawn().Resolve(Context()));

        Assert.AreEqual("targetTile", error.Key);
    }

    [Test]
    public void Spawn_Rejects_When_Caster_Does_Not_Exist()
    {
        var result = Spawn().Resolve(SpawnContext(new HexCoord(0, 1), casterId: 999));

        Assert.AreEqual(999, ErrorOf<UnitNotFoundError>(result).UnitId);
    }

    [Test]
    public void Spawn_Rejects_Tile_Outside_Range()
    {
        var result = Spawn().Resolve(SpawnContext(new HexCoord(0, 3), min: 1, max: 2));

        var error = ErrorOf<TargetOutOfRangeError>(result);
        Assert.AreEqual(new HexCoord(0, 3), error.Target);
    }

    [Test]
    public void Spawn_Rejects_Occupied_Tile()
    {
        var result = Spawn().Resolve(SpawnContext(new HexCoord(1, 0))); // enemy stands here

        Assert.AreEqual(new HexCoord(1, 0), ErrorOf<TileOccupiedError>(result).TilePos);
    }

    [Test]
    public void Spawn_Rejects_Tile_That_Is_Not_On_The_Map()
    {
        var result = Spawn().Resolve(SpawnContext(new HexCoord(20, 0), max: 50));

        ErrorOf<TileNotFoundError>(result);
    }

    [Test]
    public void Spawn_Rejects_Unknown_Unit_Definition()
    {
        var result = Spawn(definitionId: "ghost").Resolve(SpawnContext(new HexCoord(0, 1)));

        Assert.AreEqual("ghost", ErrorOf<UnitDefinitionNotFoundError>(result).DefinitionId);
    }

    [Test]
    public void Spawn_Success_Emits_Event_With_Id_From_State_Counter()
    {
        int expectedId = _state.NextEntityId;

        var events = EventsOf(Spawn(playerId: 2).Resolve(SpawnContext(new HexCoord(0, 1))));

        var spawned = (UnitSpawnedEvent)events.Single();
        Assert.AreEqual(2, spawned.PlayerId); // owner comes from the outcome, not the caster
        Assert.AreEqual("test", spawned.DefinitionId);
        Assert.AreEqual(new HexCoord(0, 1), spawned.Position);
        Assert.AreEqual(expectedId, spawned.UnitId);
    }

    [Test]
    public void Spawn_Does_Not_Mutate_State()
    {
        int entities = _state.Entities.Count;
        int nextId = _state.NextEntityId;

        Spawn().Resolve(SpawnContext(new HexCoord(0, 1)));

        Assert.AreEqual(entities, _state.Entities.Count);
        Assert.AreEqual(nextId, _state.NextEntityId);
        Assert.IsEmpty(_state.Tiles[new HexCoord(0, 1)].EntityOccupiersIDs);
    }

    [Test]
    public void Two_Spawns_In_One_Cast_Get_Distinct_Consecutive_Ids()
    {
        var ctx = Context(
            tiles: new() { ["a"] = new HexCoord(0, 1), ["b"] = new HexCoord(-1, 1) },
            steps: new AbilityStep[]
            {
                new SelectTileStep { outputKey = "a", range = new RangeDefinition(0, 3) },
                new SelectTileStep { outputKey = "b", range = new RangeDefinition(0, 3) },
            });

        var first = (UnitSpawnedEvent)EventsOf(Spawn(key: "a").Resolve(ctx)).Single();
        var second = (UnitSpawnedEvent)EventsOf(Spawn(key: "b").Resolve(ctx)).Single();

        Assert.AreEqual(first.UnitId + 1, second.UnitId);
    }

    [Test]
    public void Spawn_Without_Range_Step_Is_A_Configuration_Bug_And_Throws()
    {
        var ctx = Context(tiles: new() { ["targetTile"] = new HexCoord(0, 1) });

        Assert.Throws<KeyNotFoundException>(() => Spawn().Resolve(ctx));
    }
}
