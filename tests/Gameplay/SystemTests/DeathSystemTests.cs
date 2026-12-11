using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

/// <summary>
/// DeathSystem is a reactor: BeatResolver applies each event of a beat, then asks it what follows.
/// When a hit left a unit without health it answers with that unit's UnitDiedEvent, which joins the
/// SAME beat, after the events the beat already held. One DeathSystem serves a whole action, so a unit
/// dies once however many beats keep hitting it.
/// </summary>
public class DeathSystemTests : TestBase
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
            .AddUnit("test", playerId: 2, position: new(3, 0), unitId: 3)
            .Build();
        _state.CurrentPlayerId = 1;
    }

    public override void TearDown()
    {
        foreach (var a in _abilities) Object.DestroyImmediate(a);
        _abilities.Clear();
        LookupField.SetValue(null, null);
        base.TearDown();
    }

    // Resolves beats the way GameSystem.Decide does, on a copy so _state stays as the test built it.
    private IReadOnlyList<EventBeat> ResolveBeats(params EventBeat[] beats)
    {
        var working = _state.Clone();
        var reactors = new IEventReactor[] { new DeathSystem() };
        return beats.Select(b => BeatResolver.Resolve(working, b, reactors)).ToList();
    }

    private IReadOnlyList<GameEvent> Resolve(params GameEvent[] events) =>
        ResolveBeats(new EventBeat(events)).Single().Events;

    private static IReadOnlyList<GameEvent> EventsOf(GameResult result)
    {
        Assert.IsInstanceOf<GameResult.Accepted>(result);
        return ((GameResult.Accepted)result).AllEvents().ToList();
    }

    private static IReadOnlyList<EventBeat> BeatsOf(GameResult result)
    {
        Assert.IsInstanceOf<GameResult.Accepted>(result);
        return ((GameResult.Accepted)result).Beats;
    }

    private static IEnumerable<System.Type> Types(EventBeat beat) => beat.Events.Select(e => e.GetType());

    // ---------- pass-through ----------

    [Test]
    public void Non_Lethal_Damage_Adds_Nothing()
    {
        var hit = new UnitDamagedEvent(1, 2, 40);

        var events = Resolve(hit);

        CollectionAssert.AreEqual(new GameEvent[] { hit }, events);
    }

    [Test]
    public void One_Short_Of_Lethal_Does_Not_Kill()
    {
        var events = Resolve(new UnitDamagedEvent(1, 2, 99));

        Assert.AreEqual(1, events.Count);
        Assert.IsEmpty(events.OfType<UnitDiedEvent>());
    }

    [Test]
    public void Events_Without_Damage_Pass_Through_Unchanged()
    {
        var move = new UnitMovedEvent(1, new[] { new HexCoord(0, 0), new HexCoord(0, 1) }, 1);

        var events = Resolve(move);

        CollectionAssert.AreEqual(new GameEvent[] { move }, events);
    }

    // ---------- lethal damage ----------

    [Test]
    public void Exactly_Lethal_Damage_Is_Followed_By_A_Death_Event()
    {
        var events = Resolve(new UnitDamagedEvent(1, 2, 100));

        Assert.AreEqual(2, events.Count);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[0]);
        var died = (UnitDiedEvent)events[1];
        Assert.AreEqual(2, died.UnitId);
        Assert.AreEqual(2, died.OwnerId);
        Assert.AreEqual(new HexCoord(1, 0), died.Position);
        Assert.AreEqual(1, died.KillerUnitId);
    }

    [Test]
    public void Overkill_Also_Kills()
    {
        var events = Resolve(new UnitDamagedEvent(1, 2, 999));

        Assert.AreEqual(1, events.OfType<UnitDiedEvent>().Count());
    }

    [Test]
    public void Uses_Current_Health_Not_Max_Health()
    {
        _state.GetEntity<UnitState>(2).Health = 30;

        var events = Resolve(new UnitDamagedEvent(1, 2, 30));

        Assert.AreEqual(1, events.OfType<UnitDiedEvent>().Count());
    }

    // ---------- several events in one beat ----------

    [Test]
    public void Hits_On_The_Same_Target_Accumulate_And_Kill_On_The_Last_One()
    {
        var events = Resolve(
            new UnitDamagedEvent(1, 2, 60),
            new UnitDamagedEvent(1, 2, 60));

        Assert.AreEqual(3, events.Count);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[0]);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[1]);
        Assert.IsInstanceOf<UnitDiedEvent>(events[2]);
    }

    [Test]
    public void Hits_That_Do_Not_Add_Up_To_Lethal_Do_Not_Kill()
    {
        var events = Resolve(
            new UnitDamagedEvent(1, 2, 40),
            new UnitDamagedEvent(1, 2, 40));

        Assert.IsEmpty(events.OfType<UnitDiedEvent>());
    }

    [Test]
    public void A_Target_Dies_Only_Once()
    {
        var events = Resolve(
            new UnitDamagedEvent(1, 2, 100),
            new UnitDamagedEvent(1, 2, 10));

        // The second hit is already in the beat when the first one's death is queued behind it.
        Assert.AreEqual(3, events.Count);
        Assert.AreEqual(1, events.OfType<UnitDiedEvent>().Count());
        Assert.IsInstanceOf<UnitDiedEvent>(events[2]);
    }

    [Test]
    public void Deaths_Come_After_The_Events_Already_In_The_Beat_In_The_Order_Of_The_Hits()
    {
        var events = Resolve(
            new UnitDamagedEvent(1, 2, 100),
            new UnitDamagedEvent(1, 3, 100));

        Assert.AreEqual(4, events.Count);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[0]);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[1]);
        Assert.AreEqual(2, ((UnitDiedEvent)events[2]).UnitId);
        Assert.AreEqual(3, ((UnitDiedEvent)events[3]).UnitId);
    }

    [Test]
    public void Damage_To_An_Unknown_Target_Is_Ignored()
    {
        var events = Resolve(new UnitDamagedEvent(1, 999, 500));

        Assert.AreEqual(1, events.Count);
    }

    // ---------- beats ----------

    [Test]
    public void Deaths_Join_The_Beat_Of_The_Lethal_Hit()
    {
        var beats = ResolveBeats(new EventBeat(new GameEvent[]
        {
            new UnitDamagedEvent(1, 2, 100),
            new UnitDamagedEvent(1, 3, 100),
        }));

        Assert.AreEqual(1, beats.Count, "Simultaneous hits and their deaths stay in one beat.");
        Assert.AreEqual(4, beats[0].Events.Count);
    }

    [Test]
    public void Beat_Boundaries_Are_Preserved_And_The_Death_Stays_In_Its_Own_Beat()
    {
        var move = new UnitMovedEvent(1, new[] { new HexCoord(0, 0), new HexCoord(0, 1) }, 1);

        var beats = ResolveBeats(
            EventBeat.Of(new UnitDamagedEvent(1, 2, 100)),
            EventBeat.Of(move));

        Assert.AreEqual(2, beats.Count);
        CollectionAssert.AreEqual(
            new[] { typeof(UnitDamagedEvent), typeof(UnitDiedEvent) },
            Types(beats[0]));
        CollectionAssert.AreEqual(new GameEvent[] { move }, beats[1].Events);
    }

    [Test]
    public void Hits_On_The_Same_Target_Accumulate_Across_Beats()
    {
        var beats = ResolveBeats(
            EventBeat.Of(new UnitDamagedEvent(1, 2, 60)),
            EventBeat.Of(new UnitDamagedEvent(1, 2, 60)));

        Assert.AreEqual(2, beats.Count);
        Assert.IsEmpty(beats[0].Events.OfType<UnitDiedEvent>(), "60 of 100 is not lethal.");
        Assert.IsInstanceOf<UnitDiedEvent>(beats[1].Events[1], "The second hit kills, in its own beat.");
    }

    [Test]
    public void A_Target_Dies_Only_Once_Across_Beats()
    {
        var beats = ResolveBeats(
            EventBeat.Of(new UnitDamagedEvent(1, 2, 100)),
            EventBeat.Of(new UnitDamagedEvent(1, 2, 10)));

        Assert.AreEqual(1, beats.SelectMany(b => b.Events).OfType<UnitDiedEvent>().Count());
    }

    [Test]
    public void Non_Lethal_Beats_Keep_Their_Events_And_Their_Boundaries()
    {
        var first = new UnitDamagedEvent(1, 2, 10);
        var second = new UnitDamagedEvent(1, 3, 10);

        var beats = ResolveBeats(EventBeat.Of(first), EventBeat.Of(second));

        Assert.AreEqual(2, beats.Count);
        CollectionAssert.AreEqual(new GameEvent[] { first }, beats[0].Events);
        CollectionAssert.AreEqual(new GameEvent[] { second }, beats[1].Events);
    }

    // ---------- through GameSystem.Decide ----------

    private void RegisterNuke()
    {
        var nuke = ScriptableObject.CreateInstance<AbilityDefinition>();
        nuke.NameId = "nuke";
        nuke.Steps = new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 2) },
        };
        nuke.Outcomes = new List<AbilityOutcome>
        {
            new DamageOutcome { attack = new AttackDefinition(200, 0f) },
        };
        _abilities.Add(nuke);
        LookupField.SetValue(null, new Dictionary<string, AbilityDefinition> { ["nuke"] = nuke });
    }

    private static CastAbilityAction Nuke(int targetUnit) =>
        new(1, 1, "nuke", new Dictionary<string, int> { ["targetUnit"] = targetUnit }, null);

    [Test]
    public void Decide_Adds_The_Death_For_A_Lethal_Ability()
    {
        RegisterNuke();

        var result = GameSystem.Decide(_state, Nuke(2));

        Assert.AreEqual(1, BeatsOf(result).Count, "The cast and the death it causes are one instant.");
        var events = EventsOf(result);
        Assert.AreEqual(2, events.Count);
        Assert.IsInstanceOf<UnitDamagedEvent>(events[0]);
        Assert.AreEqual(2, ((UnitDiedEvent)events[1]).UnitId);
    }

    [Test]
    public void Decide_Does_Not_Mutate_The_State_It_Reads()
    {
        RegisterNuke();

        GameSystem.Decide(_state, Nuke(2));

        Assert.AreEqual(100, _state.GetEntity<UnitState>(2).Health);
        Assert.AreEqual(3, _state.Entities.Count);
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, _state.UnitQueue);
    }

    [Test]
    public void Decide_Leaves_Non_Lethal_Actions_Alone()
    {
        var result = GameSystem.Decide(_state, new EndTurnAction(1));

        Assert.IsEmpty(EventsOf(result).OfType<UnitDiedEvent>());
    }

    [Test]
    public void Decide_Leaves_Rejections_Alone()
    {
        var result = GameSystem.Decide(_state, new EndTurnAction(2)); // not P2's turn

        Assert.IsInstanceOf<GameResult.Rejected>(result);
    }
}
