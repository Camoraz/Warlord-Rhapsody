using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NSubstitute;
using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Presentation.Input;

/// <summary>
/// Shared scenario for the input tests.
///
/// Layout (player 1 = team 0, player 2 = team 1, player 1 to act, unit 1 is the active unit):
///   unit 1  friendly, the caster     at (0, 0)
///   unit 2  enemy                    at (1, 0)
///   unit 3  friendly, not its turn   at (-1, 0)
///
/// <see cref="ctx"/> is a "capturing" context: state changes are only recorded in
/// <see cref="transitions"/> (the next state is never entered), so a state can be tested in isolation.
/// </summary>
public abstract class InputTestBase : TestBase
{
    protected static readonly HexCoord CasterPos = new(0, 0);
    protected static readonly HexCoord EnemyPos = new(1, 0);
    protected static readonly HexCoord AllyPos = new(-1, 0);
    protected static readonly HexCoord FreeTile = new(0, 1);
    protected static readonly HexCoord FarTile = new(4, 0);      // on the map, outside range 1-2 of the caster
    protected static readonly HexCoord OffMapTile = new(50, 50); // not on the map

    private static readonly FieldInfo AbilityLookup =
        typeof(AbilityDB).GetField("lookup", BindingFlags.NonPublic | BindingFlags.Static);

    protected GameState state;
    protected ILocalView view;
    protected InputContext ctx;
    protected readonly List<GameAction> dispatched = new();
    protected readonly List<IInputState> transitions = new();

    protected HashSet<HexCoord> lastAttackTiles;
    protected HashSet<HexCoord> lastAttackTargets;

    private readonly List<AbilityDefinition> createdAbilities = new();

    [SetUp]
    public void BaseSetUp()
    {
        dispatched.Clear();
        transitions.Clear();
        lastAttackTiles = null;
        lastAttackTargets = null;

        state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .WithTurn(1)
            .WithQueue(1, 2, 3)
            .AddPlayer(playerId: 1)
            .AddPlayer(playerId: 2, teamId: 1)
            .AddUnit("friendly_infantry", playerId: 1, position: CasterPos, unitId: 1)
            .AddUnit("enemy_infantry", playerId: 2, position: EnemyPos, unitId: 2)
            .AddUnit("friendly_infantry", playerId: 1, position: AllyPos, unitId: 3)
            .Build();
        state.CurrentPlayerId = 1;

        view = Substitute.For<ILocalView>();
        view.When(v => v.SetAttackRange(Arg.Any<ISet<HexCoord>>(), Arg.Any<ISet<HexCoord>>()))
            .Do(ci =>
            {
                lastAttackTiles = new HashSet<HexCoord>(ci.ArgAt<ISet<HexCoord>>(0));
                lastAttackTargets = new HashSet<HexCoord>(ci.ArgAt<ISet<HexCoord>>(1));
            });

        ctx = new InputContext(
            () => state,
            action => dispatched.Add(action),
            view,
            next => transitions.Add(next),
            localPlayerId: 1);
    }

    public override void TearDown()
    {
        foreach (var ability in createdAbilities)
            Object.DestroyImmediate(ability);
        createdAbilities.Clear();
        AbilityLookup.SetValue(null, null);
        base.TearDown();
    }

    protected UnitState Unit(int id) => state.GetEntity<UnitState>(id);

    protected void GiveAbilities(int unitId, params string[] abilityIds) =>
        Unit(unitId).Definition.abilities = abilityIds.ToList();

    protected AbilityDefinition MakeAbility(string id, List<AbilityStep> steps, List<AbilityOutcome> outcomes)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDefinition>();
        ability.NameId = id;
        ability.Steps = steps;
        ability.Outcomes = outcomes;
        createdAbilities.Add(ability);
        return ability;
    }

    /// <summary>Select an enemy within 1-2 tiles, then a tile next to the caster; damage and spawn a unit.</summary>
    protected AbilityDefinition MakeSmite(string id = "smite") => MakeAbility(id,
        new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 2) },
            new SelectTileStep { range = new RangeDefinition(1, 1) },
        },
        new List<AbilityOutcome>
        {
            new DamageOutcome { attack = new AttackDefinition(25, 0f) },
            new SpawnUnitOutcome { PlayerId = 1, DefinitionId = "friendly_infantry" },
        });

    protected AbilityExecutionContext MakeAbilityContext(AbilityDefinition ability, int casterId = 1) =>
        new(state, playerId: 1, unitId: casterId, units: null, tiles: null, steps: ability.Steps);

    /// <summary>Registers the abilities so AbilityDB.Get finds them without loading Resources.</summary>
    protected static void InjectAbilities(params AbilityDefinition[] abilities) =>
        AbilityLookup.SetValue(null, abilities.ToDictionary(a => a.NameId));

    /// <summary>The state the code under test last asked to switch to.</summary>
    protected T LastTransition<T>() where T : class, IInputState
    {
        Assert.IsNotEmpty(transitions, "Expected a state transition but none happened.");
        Assert.IsInstanceOf<T>(transitions.Last());
        return (T)transitions.Last();
    }
}
