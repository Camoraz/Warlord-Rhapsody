using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

public class AbilitySystemTests : TestBase
{
    private GameState state;
    private UnitState testUnit1;
    private UnitState testUnit2;

    [SetUp]
    public void SetUp()
    {
        state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddUnit("test_unit1", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test_unit2", playerId: 2, position: new(1, 0), unitId: 2)
            .AddPlayer(playerId: 1)
            .Build();

        testUnit1 = state.GetEntity<UnitState>(1);
        testUnit2 = state.GetEntity<UnitState>(2);
    }

    [Test]
    public void ExecutionContext_Stores_And_Retrieves_Values_Correctly()
    {
        var runtime = new AbilityExecutionContext(state, 1, 1, null, null, null);
        
        runtime.SetTile("targetTile", new HexCoord(2, 2));
        runtime.SetUnit("targetUnit", 42);

        Assert.AreEqual(new HexCoord(2, 2), runtime.GetTile("targetTile"));
        Assert.AreEqual(42, runtime.GetUnit("targetUnit"));
    }

    [Test]
    public void ExecutionContext_Extracts_Range_Constraints_From_Steps()
    {
        var steps = new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 3) }
        };

        var runtime = new AbilityExecutionContext(state, 1, 1, null, null, steps);
        var range = runtime.GetRangeConstraint("targetUnit");

        Assert.AreEqual(1, range.MinRange);
        Assert.AreEqual(3, range.MaxRange);
    }

    [Test]
    public void Ability_Succeeds_When_Target_Is_Within_Range()
    {
        // Arrange: Create a dynamic AbilityDefinition using ScriptableObject
        var ability = ScriptableObject.CreateInstance<AbilityDefinition>();
        
        // testUnit1 is at (0,0), testUnit2 is at (1,0). Distance = 1. 
        // Setting range to [1, 2] means testUnit2 is valid.
        ability.Steps = new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 2) }
        };
        
        ability.Outcomes = new List<AbilityOutcome>
        {
            new DamageOutcome 
            { 
                TargetUnitKey = "targetUnit", 
                attack = new AttackDefinition(30, 0.5f) 
            }
        };

        var units = new Dictionary<string, int> { { "targetUnit", 2 } };
        var tiles = new Dictionary<string, HexCoord>();

        // Act
        var result = ability.Execute(state, 1, 1, units, tiles);

        // Assert
        Assert.IsInstanceOf<GameResult.Accepted>(result, "Ability execution should have succeeded.");
        var accepted = (GameResult.Accepted)result;
        Assert.AreEqual(1, accepted.Beats.Count);
        Assert.AreEqual(1, accepted.Beats[0].Events.Count);
        
        var damageEvent = accepted.Beats[0].Events[0] as UnitDamagedEvent;
        Assert.IsNotNull(damageEvent);
        Assert.AreEqual(1, damageEvent.SourceUnitId);
        Assert.AreEqual(2, damageEvent.TargetUnitId);
        Assert.AreEqual(30, damageEvent.DamageAmount);
    }

    [Test]
    public void Ability_Fails_When_Target_Is_Out_Of_Range()
    {
        // Arrange: Create a dynamic AbilityDefinition
        var ability = ScriptableObject.CreateInstance<AbilityDefinition>();
        
        // testUnit2 is at distance 1. Setting range to [3, 5] makes it out of range.
        ability.Steps = new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(3, 5) }
        };
        
        ability.Outcomes = new List<AbilityOutcome>
        {
            new DamageOutcome 
            { 
                TargetUnitKey = "targetUnit", 
                attack = new AttackDefinition(30, 0.5f) 
            }
        };

        var units = new Dictionary<string, int> { { "targetUnit", 2 } };
        var tiles = new Dictionary<string, HexCoord>();

        // Act
        var result = ability.Execute(state, 1, 1, units, tiles);

        // Assert
        Assert.IsInstanceOf<GameResult.Rejected>(result, "Ability execution should have failed due to range constraint.");
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<TargetOutOfRangeError>(rejected.Error);
    }

    [Test]
    public void CastAbilityAction_Fails_When_Ability_Not_Found()
    {
        LogAssert.Expect(LogType.Error, "Ability not found: invalid_ability");

        var state = new GameState();
        var action = new CastAbilityAction(1, 1, "invalid_ability", null, null);
        var result = action.Execute(state);

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        var rejected = (GameResult.Rejected)result;
        Assert.IsInstanceOf<AbilityNotFoundError>(rejected.Error);
    }

    [Test]
    public void RangeDefinition_IsWithinRange_ReturnsTrue_When_Within_Bounds()
    {
        var range = new RangeDefinition(1, 3);
        var origin = new HexCoord(0, 0);
        
        // Distances 1, 2, and 3 should be within range [1, 3]
        var targetAt1 = new HexCoord(1, 0); // Distance = 1
        var targetAt2 = new HexCoord(2, 0); // Distance = 2
        var targetAt3 = new HexCoord(3, 0); // Distance = 3

        Assert.IsTrue(range.IsWithinRange(origin, targetAt1), "Distance 1 should be within range [1, 3].");
        Assert.IsTrue(range.IsWithinRange(origin, targetAt2), "Distance 2 should be within range [1, 3].");
        Assert.IsTrue(range.IsWithinRange(origin, targetAt3), "Distance 3 should be within range [1, 3].");
    }

    [Test]
    public void RangeDefinition_IsWithinRange_ReturnsFalse_When_Outside_Bounds()
    {
        var range = new RangeDefinition(1, 2);
        var origin = new HexCoord(0, 0);
        
        // Distance 0 (too close) and Distance 3 (too far) should be out of range
        var targetAt0 = new HexCoord(0, 0); // Distance = 0
        var targetAt3 = new HexCoord(3, 0); // Distance = 3

        Assert.IsFalse(range.IsWithinRange(origin, targetAt0), "Distance 0 should be out of range [1, 2].");
        Assert.IsFalse(range.IsWithinRange(origin, targetAt3), "Distance 3 should be out of range [1, 2].");
    }

    [Test]
    public void RangeDefinition_IsWithinRange_Handles_Zero_MinRange()
    {
        // A range starting at 0 should allow self-targeting or adjacent targets up to max
        var range = new RangeDefinition(0, 2);
        var origin = new HexCoord(0, 0);
        
        var targetAt0 = new HexCoord(0, 0); // Distance = 0
        var targetAt2 = new HexCoord(2, 0); // Distance = 2
        var targetAt3 = new HexCoord(3, 0); // Distance = 3

        Assert.IsTrue(range.IsWithinRange(origin, targetAt0), "Distance 0 should be within range [0, 2].");
        Assert.IsTrue(range.IsWithinRange(origin, targetAt2), "Distance 2 should be within range [0, 2].");
        Assert.IsFalse(range.IsWithinRange(origin, targetAt3), "Distance 3 should be out of range [0, 2].");
    }
}