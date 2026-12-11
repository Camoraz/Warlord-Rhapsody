using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// AbilityDefinition.Execute composition, CastAbilityAction, and AbilityDB lookups.
/// </summary>
public class AbilityCastTests : TestBase
{
    private static readonly FieldInfo LookupField =
        typeof(AbilityDB).GetField("lookup", BindingFlags.NonPublic | BindingFlags.Static);

    private GameState _state;
    private readonly List<AbilityDefinition> _abilities = new();

    [SetUp]
    public void SetUp()
    {
        _state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(1, 0), unitId: 2)
            .Build();
    }

    public override void TearDown()
    {
        foreach (var a in _abilities) UnityEngine.Object.DestroyImmediate(a);
        _abilities.Clear();
        LookupField.SetValue(null, null);
        base.TearDown();
    }

    private AbilityDefinition MakeAbility(string id, List<AbilityStep> steps, List<AbilityOutcome> outcomes)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDefinition>();
        ability.NameId = id;
        ability.Steps = steps;
        ability.Outcomes = outcomes;
        _abilities.Add(ability);
        return ability;
    }

    // Damage the enemy and spawn a unit next to the caster.
    private AbilityDefinition MakeSmite(string id = "smite") => MakeAbility(id,
        new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 2) },
            new SelectTileStep { range = new RangeDefinition(1, 1) },
        },
        new List<AbilityOutcome>
        {
            new DamageOutcome { attack = new AttackDefinition(25, 0f) },
            new SpawnUnitOutcome { PlayerId = 1, DefinitionId = "test" },
        });

    private static readonly Dictionary<string, int> Enemy = new() { ["targetUnit"] = 2 };
    private static readonly Dictionary<string, HexCoord> FreeTile = new() { ["targetTile"] = new HexCoord(0, 1) };

    // ---------- AbilityDefinition.Execute ----------

    [Test]
    public void Execute_Returns_Events_Of_All_Outcomes_In_Order_In_A_Single_Beat()
    {
        var result = MakeSmite().Execute(_state, 1, 1, Enemy, FreeTile);

        Assert.IsInstanceOf<GameResult.Accepted>(result);
        var beats = ((GameResult.Accepted)result).Beats;
        Assert.AreEqual(1, beats.Count, "One cast happens at one instant.");
        var events = beats[0].Events;
        Assert.AreEqual(2, events.Count);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[0]);
        Assert.IsInstanceOf<UnitSpawnedEvent>(events[1]);
    }

    [Test]
    public void Execute_Puts_Every_Single_Beat_Outcome_Into_The_Same_Beat()
    {
        // An AoE built from one damage outcome per target.
        var blast = MakeAbility("blast",
            new List<AbilityStep>
            {
                new SelectEnemyStep { outputKey = "a", range = new RangeDefinition(0, 2) },
                new SelectEnemyStep { outputKey = "b", range = new RangeDefinition(0, 2) },
            },
            new List<AbilityOutcome>
            {
                new DamageOutcome { TargetUnitKey = "a", attack = new AttackDefinition(10, 0f) },
                new DamageOutcome { TargetUnitKey = "b", attack = new AttackDefinition(10, 0f) },
            });

        var result = blast.Execute(_state, 1, 1, new Dictionary<string, int> { ["a"] = 2, ["b"] = 1 }, null);

        var beats = ((GameResult.Accepted)result).Beats;
        Assert.AreEqual(1, beats.Count);
        CollectionAssert.AreEqual(
            new[] { 2, 1 },
            beats[0].Events.Cast<UnitDamagedEvent>().Select(e => e.TargetUnitId));
    }

    [Test]
    public void Execute_Merges_Outcome_Timelines_Beat_By_Beat()
    {
        var a0 = new UnitDamagedEvent(1, 2, 1);
        var a1 = new UnitDamagedEvent(1, 2, 2);
        var b0 = new UnitDamagedEvent(1, 2, 3);
        var ability = MakeAbility("timelines", new List<AbilityStep>(), new List<AbilityOutcome>
        {
            new ScriptedOutcome(EventBeat.Of(a0), EventBeat.Of(a1)), // two beats
            new ScriptedOutcome(EventBeat.Of(b0)),                   // one beat
        });

        var beats = ((GameResult.Accepted)ability.Execute(_state, 1, 1, null, null)).Beats;

        Assert.AreEqual(2, beats.Count);
        CollectionAssert.AreEqual(new GameEvent[] { a0, b0 }, beats[0].Events, "Beat 0 holds beat 0 of every outcome.");
        CollectionAssert.AreEqual(new GameEvent[] { a1 }, beats[1].Events);
    }

    [Test]
    public void Execute_Rejects_Whole_Cast_When_Any_Outcome_Rejects()
    {
        // Damage is fine, but the spawn tile is occupied: nothing must come out of the cast.
        var occupied = new Dictionary<string, HexCoord> { ["targetTile"] = new HexCoord(1, 0) };

        var result = MakeSmite().Execute(_state, 1, 1, Enemy, occupied);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        Assert.IsInstanceOf<TileOccupiedError>(((GameResult.Rejected)result).Error);
    }

    [Test]
    public void Execute_Stops_At_The_First_Rejecting_Outcome()
    {
        // The first outcome already fails (no target); that error, not a later one, is reported.
        var result = MakeSmite().Execute(_state, 1, 1,
            new Dictionary<string, int>(),       // no targetUnit
            new Dictionary<string, HexCoord>()); // no targetTile either

        var error = (MissingAbilityTargetError)((GameResult.Rejected)result).Error;
        Assert.AreEqual("targetUnit", error.Key);
    }

    [Test]
    public void Execute_Without_Outcomes_Is_Accepted_With_No_Beats()
    {
        var ability = MakeAbility("noop", new List<AbilityStep>(), new List<AbilityOutcome>());

        var result = ability.Execute(_state, 1, 1, null, null);

        Assert.IsEmpty(((GameResult.Accepted)result).Beats);
    }

    [Test]
    public void Execute_Does_Not_Mutate_State()
    {
        MakeSmite().Execute(_state, 1, 1, Enemy, FreeTile);

        Assert.AreEqual(100, _state.GetEntity<UnitState>(2).Health);
        Assert.AreEqual(2, _state.Entities.Count);
        Assert.AreEqual(3, _state.NextEntityId);
    }

    // ---------- CastAbilityAction ----------

    [Test]
    public void CastAbilityAction_Null_Maps_Become_Empty()
    {
        var action = new CastAbilityAction(1, 1, "x", null, null);

        Assert.IsEmpty(action.Units);
        Assert.IsEmpty(action.Tiles);
    }

    [Test]
    public void CastAbilityAction_Copies_Maps_So_The_Action_Cannot_Change()
    {
        var units = new Dictionary<string, int> { ["targetUnit"] = 2 };
        var tiles = new Dictionary<string, HexCoord> { ["targetTile"] = new HexCoord(0, 1) };
        var action = new CastAbilityAction(1, 1, "x", units, tiles);

        units["targetUnit"] = 99;
        tiles.Clear();

        Assert.AreEqual(2, action.Units["targetUnit"]);
        Assert.AreEqual(new HexCoord(0, 1), action.Tiles["targetTile"]);
    }

    [Test]
    public void CastAbilityAction_Execute_Null_State_Throws()
    {
        var action = new CastAbilityAction(1, 1, "x", null, null);

        Assert.Throws<ArgumentNullException>(() => action.Execute(null));
    }

    [Test]
    public void CastAbilityAction_Execute_Runs_The_Registered_Ability()
    {
        InjectAbilities(MakeSmite("smite"));
        var action = new CastAbilityAction(1, 1, "smite", Enemy, FreeTile);

        var result = action.Execute(_state);

        var events = ((GameResult.Accepted)result).AllEvents().ToList();
        Assert.AreEqual(2, events.Count);
        Assert.AreEqual(25, ((UnitDamagedEvent)events[0]).DamageAmount);
    }

    [Test]
    public void CastAbilityAction_Works_Through_GameSystem_Turn_Rules()
    {
        InjectAbilities(MakeSmite("smite"));
        _state.CurrentPlayerId = 2; // not player 1's turn

        var result = GameSystem.Decide(_state, new CastAbilityAction(1, 1, "smite", Enemy, FreeTile));

        Assert.IsInstanceOf<PlayerOutOfTurnError>(((GameResult.Rejected)result).Error);
    }

    // ---------- AbilityDB ----------

    [Test]
    public void AbilityDB_Get_Returns_Known_Ability()
    {
        var ability = MakeSmite("smite");
        InjectAbilities(ability);

        Assert.AreSame(ability, AbilityDB.Get("smite"));
    }

    // Replaces AbilityDB's lookup (normally filled from Resources) with test abilities.
    private static void InjectAbilities(params AbilityDefinition[] abilities)
    {
        LookupField.SetValue(null, abilities.ToDictionary(a => a.NameId));
    }
}
