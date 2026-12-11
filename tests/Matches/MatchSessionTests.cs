using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Matches.Domain;

/// <summary>
/// MatchSession.Handle: an action resolves as a timeline of beats. After each beat has been applied
/// completely, the victory condition is evaluated; a decided match records a MatchEndedEvent (as a beat
/// of its own, after the deciding beat), drops the action's remaining beats and becomes Finished.
/// </summary>
public class MatchSessionTests : TestBase
{
    private static readonly FieldInfo LookupField =
        typeof(AbilityDB).GetField("lookup", BindingFlags.NonPublic | BindingFlags.Static);

    private readonly List<AbilityDefinition> _abilities = new();
    private MatchSession _session;

    private sealed class FakeVictory : IVictoryCondition
    {
        public int Calls;
        public int WinningTeam = 7;

        public bool ShouldEvaluate(EventBeat b) => b.Events.Any(e => e is UnitDiedEvent);

        public bool TryEvaluate(IReadOnlyGameState state, out MatchEndedEvent ended)
        {
            Calls++;
            ended = new MatchEndedEvent(WinningTeam);
            return true;
        }
    }

    /// <summary>Never decides anything; remembers how many entities each evaluation saw.</summary>
    private sealed class RecordingVictory : IVictoryCondition
    {
        public readonly List<int> EntitiesSeen = new();

        public bool ShouldEvaluate(EventBeat b) => b.Events.Any(e => e is UnitDiedEvent);

        public bool TryEvaluate(IReadOnlyGameState state, out MatchEndedEvent ended)
        {
            EntitiesSeen.Add(state.Entities.Count());
            ended = null;
            return false;
        }
    }

    [SetUp]
    public void SetUp()
    {
        var nuke = Ability("nuke",
            new List<AbilityStep> { new SelectEnemyStep { range = new RangeDefinition(1, 2) } },
            new List<AbilityOutcome> { new DamageOutcome { attack = new AttackDefinition(200, 0f) } });

        // An AoE: one damage outcome per target, so both hits resolve in the same beat.
        var blast = Ability("blast",
            new List<AbilityStep>
            {
                new SelectEnemyStep { outputKey = "a", range = new RangeDefinition(0, 2) },
                new SelectEnemyStep { outputKey = "b", range = new RangeDefinition(0, 2) },
            },
            new List<AbilityOutcome>
            {
                new DamageOutcome { TargetUnitKey = "a", attack = new AttackDefinition(200, 0f) },
                new DamageOutcome { TargetUnitKey = "b", attack = new AttackDefinition(200, 0f) },
            });

        // Two beats: unit 2 is killed, and only then is unit 1 scratched.
        var scripted = Ability("scripted",
            new List<AbilityStep>(),
            new List<AbilityOutcome>
            {
                new ScriptedOutcome(
                    EventBeat.Of(new UnitDamagedEvent(1, 2, 200)),
                    EventBeat.Of(new UnitDamagedEvent(1, 1, 5))),
            });

        LookupField.SetValue(null, new Dictionary<string, AbilityDefinition>
        {
            ["nuke"] = nuke,
            ["blast"] = blast,
            ["scripted"] = scripted,
        });

        _session = NewSession();
    }

    private AbilityDefinition Ability(string id, List<AbilityStep> steps, List<AbilityOutcome> outcomes)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDefinition>();
        ability.NameId = id;
        ability.Steps = steps;
        ability.Outcomes = outcomes;
        _abilities.Add(ability);
        return ability;
    }

    public override void TearDown()
    {
        foreach (var a in _abilities) UnityEngine.Object.DestroyImmediate(a);
        _abilities.Clear();
        LookupField.SetValue(null, null);
        base.TearDown();
    }

    // P1 (team 0): unit 1 at (0,0). P2 (team 1): unit 2 at (1,0) and unit 3 at (1,1). P1 acts first.
    private static GameState NewState()
    {
        var state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1, teamId: 0)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(1, 0), unitId: 2)
            .AddUnit("test", playerId: 2, position: new(1, 1), unitId: 3)
            .Build();
        state.CurrentPlayerId = 1;
        return state;
    }

    // P1 (team 0): unit 1 at (0,0). P2 (team 1): unit 2 at (1,0). P1 acts first.
    private static GameState DuelState()
    {
        var state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1, teamId: 0)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(1, 0), unitId: 2)
            .Build();
        state.CurrentPlayerId = 1;
        return state;
    }

    private static MatchSession NewSession(IVictoryCondition victory = null, GameState state = null, bool start = true)
    {
        var config = new MatchConfiguration(
            MatchId.New(), new ModeId("duel"), new MapId("test-map"), 0,
            new[]
            {
                new SeatAssignment(new AccountId("a"), 1, 0, "A"),
                new SeatAssignment(new AccountId("b"), 2, 1, "B"),
            });

        var session = new MatchSession(config, state ?? NewState(), victory: victory);
        if (start)
            session.Start();
        return session;
    }

    private static CastAbilityAction Nuke(int targetUnit) =>
        new(1, 1, "nuke", new Dictionary<string, int> { ["targetUnit"] = targetUnit }, null);

    private static CastAbilityAction Blast(int a, int b) =>
        new(1, 1, "blast", new Dictionary<string, int> { ["a"] = a, ["b"] = b }, null);

    private static IReadOnlyList<GameEvent> EventsOf(GameResult result) => BeatsOf(result).SelectMany(b => b.Events).ToList();

    private static IReadOnlyList<EventBeat> BeatsOf(GameResult result)
    {
        Assert.IsInstanceOf<GameResult.Accepted>(result);
        return ((GameResult.Accepted)result).Beats;
    }

    private static IEnumerable<Type> Types(EventBeat beat) => beat.Events.Select(e => e.GetType());

    // ---------- a kill that does not decide the match ----------

    [Test]
    public void A_Kill_That_Leaves_An_Enemy_Does_Not_End_The_Match()
    {
        var result = _session.Handle(Nuke(2));
        var events = EventsOf(result);

        Assert.AreEqual(MatchStatus.InProgress, _session.Status);
        Assert.AreEqual(1, BeatsOf(result).Count);
        CollectionAssert.AreEqual(
            new[] { typeof(UnitDamagedEvent), typeof(UnitDiedEvent) },
            events.Select(e => e.GetType()));
    }

    // ---------- the kill that decides it ----------

    [Test]
    public void Killing_The_Last_Enemy_Ends_The_Match_With_A_Win()
    {
        _session.Handle(Nuke(2));

        var result = _session.Handle(Nuke(3));
        var events = EventsOf(result);

        Assert.AreEqual(MatchStatus.Finished, _session.Status);
        CollectionAssert.AreEqual(
            new[] { typeof(UnitDamagedEvent), typeof(UnitDiedEvent), typeof(MatchEndedEvent) },
            events.Select(e => e.GetType()));
        var ended = (MatchEndedEvent)events[2];
        Assert.AreEqual(0, ended.WinningTeamId);
        Assert.IsFalse(ended.IsDraw);
    }

    [Test]
    public void The_End_Of_The_Match_Is_Recorded_In_The_Event_And_Action_Logs()
    {
        _session.Handle(Nuke(2));
        _session.Handle(Nuke(3));

        var last = _session.EventLog.Last();
        Assert.IsInstanceOf<MatchEndedEvent>(last.Event);
        Assert.AreEqual(_session.Version, last.Seq);

        var lastAction = _session.ActionLog.Last();
        Assert.AreEqual(3, lastAction.EventCount);
        Assert.AreEqual(last.Seq - 2, lastAction.FirstEventSeq);
    }

    [Test]
    public void The_Final_State_Has_No_Dead_Units()
    {
        _session.Handle(Nuke(2));
        _session.Handle(Nuke(3));

        CollectionAssert.AreEqual(new[] { 1 }, _session.State.Entities.Select(e => e.Id));
    }

    // ---------- after the end ----------

    [Test]
    public void Actions_After_The_End_Are_Rejected()
    {
        _session.Handle(Nuke(2));
        _session.Handle(Nuke(3));

        var result = _session.Handle(new EndTurnAction(1));

        var error = (MatchNotInProgressError)((GameResult.Rejected)result).Error;
        Assert.AreEqual(MatchStatus.Finished, error.Status);
    }

    [Test]
    public void A_Finished_Match_Cannot_Be_Abandoned()
    {
        _session.Handle(Nuke(2));
        _session.Handle(Nuke(3));

        Assert.Throws<InvalidOperationException>(() => _session.Abandon());
    }

    [Test]
    public void Replaying_The_Event_Log_Rebuilds_The_Final_State()
    {
        // This is what a client attaching to (or reconnecting to) a match does.
        _session.Handle(Nuke(2));
        _session.Handle(Nuke(3));

        var replayed = NewState();
        foreach (var recorded in _session.EventsSince(0))
            GameEventApplier.Apply(replayed, recorded.Event);

        CollectionAssert.AreEqual(
            _session.State.Entities.Select(e => e.Id),
            ((IReadOnlyGameState)replayed).Entities.Select(e => e.Id));
        Assert.AreEqual(1, replayed.UnitQueue.Count);
    }

    // ---------- when the condition is evaluated ----------

    [Test]
    public void The_Condition_Is_Only_Evaluated_After_A_Death()
    {
        var victory = new FakeVictory();
        var session = NewSession(victory);

        session.Handle(new EndTurnAction(1));
        Assert.AreEqual(0, victory.Calls);
        Assert.AreEqual(MatchStatus.InProgress, session.Status);
    }

    [Test]
    public void The_Injected_Condition_Decides_The_Result_After_A_Death()
    {
        var victory = new FakeVictory { WinningTeam = 7 };
        var session = NewSession(victory);

        var events = EventsOf(session.Handle(Nuke(2)));

        Assert.AreEqual(1, victory.Calls);
        Assert.AreEqual(MatchStatus.Finished, session.Status);
        Assert.AreEqual(7, ((MatchEndedEvent)events.Last()).WinningTeamId);
    }

    [Test]
    public void Starting_Deployment_Does_Not_End_The_Match()
    {
        // Only team 0 has units while the starting units are being deployed. That must not count as a win.
        var state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1, teamId: 0)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .Build();
        state.CurrentPlayerId = 1;
        var session = NewSession(state: state, start: false);

        var result = session.HandleSetup(new SpawnUnitAction(1, "test", new HexCoord(2, 2)));

        Assert.IsInstanceOf<GameResult.Accepted>(result);
        Assert.AreEqual(MatchStatus.Created, session.Status);
        Assert.AreEqual(1, session.EventLog.Count);
        Assert.AreEqual(1, session.EventLog[0].BeatSeq);
    }

    [Test]
    public void HandleSetup_Is_Rejected_After_Start()
    {
        var result = _session.HandleSetup(new SpawnUnitAction(1, "test", new HexCoord(2, 2)));

        Assert.IsInstanceOf<GameResult.Rejected>(result);
    }

    [Test]
    public void A_Rejected_Action_Never_Evaluates_Or_Ends_The_Match()
    {
        var victory = new FakeVictory();
        var session = NewSession(victory);

        var result = session.Handle(new CastAbilityAction(2, 1, "nuke",
            new Dictionary<string, int> { ["targetUnit"] = 2 }, null)); // not P2's unit/turn

        Assert.IsInstanceOf<GameResult.Rejected>(result);
        Assert.AreEqual(0, victory.Calls);
        Assert.AreEqual(MatchStatus.InProgress, session.Status);
    }

    // ---------- beats ----------

    [Test]
    public void The_End_Of_The_Match_Is_A_Beat_Of_Its_Own_After_The_Deciding_Beat()
    {
        _session.Handle(Nuke(2));

        var beats = BeatsOf(_session.Handle(Nuke(3)));

        Assert.AreEqual(2, beats.Count);
        CollectionAssert.AreEqual(new[] { typeof(UnitDamagedEvent), typeof(UnitDiedEvent) }, Types(beats[0]));
        CollectionAssert.AreEqual(new[] { typeof(MatchEndedEvent) }, Types(beats[1]));
    }

    [Test]
    public void Every_Recorded_Event_Carries_The_Number_Of_Its_Beat()
    {
        _session.Handle(Nuke(2));   // beat 1: hit + death
        _session.Handle(Nuke(3));   // beat 2: hit + death, beat 3: match ended

        CollectionAssert.AreEqual(
            new[] { 1, 1, 2, 2, 3 },
            _session.EventLog.Select(r => r.BeatSeq));
    }

    [Test]
    public void Replaying_The_Log_Beat_By_Beat_Rebuilds_The_Final_State()
    {
        _session.Handle(Nuke(2));
        _session.Handle(Nuke(3));

        var replayed = NewState();
        foreach (var group in _session.EventLog.GroupBy(r => r.BeatSeq))
            GameEventApplier.Apply(replayed, new EventBeat(group.Select(r => r.Event)));

        CollectionAssert.AreEqual(
            _session.State.Entities.Select(e => e.Id),
            ((IReadOnlyGameState)replayed).Entities.Select(e => e.Id));
    }

    [TestCase(2, 1)]
    [TestCase(1, 2)]
    public void An_Explosion_That_Kills_Both_Sides_In_One_Beat_Is_A_Draw_Whatever_The_Hit_Order(int first, int second)
    {
        var session = NewSession(state: DuelState());

        var beats = BeatsOf(session.Handle(Blast(first, second)));

        Assert.AreEqual(MatchStatus.Finished, session.Status);
        Assert.AreEqual(2, beats.Count);
        Assert.AreEqual(4, beats[0].Events.Count, "Both hits and both deaths are one instant.");
        var ended = (MatchEndedEvent)beats[1].Events.Single();
        Assert.IsTrue(ended.IsDraw);
    }

    [Test]
    public void Victory_Is_Evaluated_Once_Per_Beat_And_Sees_The_Whole_Beat()
    {
        var victory = new RecordingVictory();
        var session = NewSession(victory);

        session.Handle(Blast(2, 3)); // both enemies die in one beat

        CollectionAssert.AreEqual(new[] { 1 }, victory.EntitiesSeen,
            "One evaluation, after both deaths were applied: only the caster is left.");
        Assert.AreEqual(MatchStatus.InProgress, session.Status);
    }

    [Test]
    public void Victory_Is_Evaluated_Between_The_Beats_Of_One_Action()
    {
        var victory = new RecordingVictory();
        var session = NewSession(victory); // team 1 has units 2 and 3, so nobody wins

        session.Handle(new CastAbilityAction(1, 1, "scripted", null, null));

        // The death is in beat 1; beat 2 has none and is not evaluated.
        CollectionAssert.AreEqual(new[] { 2 }, victory.EntitiesSeen);
    }

    [Test]
    public void A_Multi_Beat_Action_Is_Applied_And_Logged_Beat_By_Beat()
    {
        var session = NewSession();

        var result = session.Handle(new CastAbilityAction(1, 1, "scripted", null, null));

        Assert.AreEqual(2, BeatsOf(result).Count);
        CollectionAssert.AreEqual(new[] { 1, 1, 2 }, session.EventLog.Select(r => r.BeatSeq));
        Assert.AreEqual(95, session.State.GetEntity<IReadOnlyUnitState>(1).Health);
        Assert.AreEqual(3, session.ActionLog.Last().EventCount);
    }

    [Test]
    public void Beats_After_The_Deciding_Beat_Are_Dropped()
    {
        var session = NewSession(state: DuelState());

        var beats = BeatsOf(session.Handle(new CastAbilityAction(1, 1, "scripted", null, null)));

        Assert.AreEqual(MatchStatus.Finished, session.Status);
        Assert.AreEqual(2, beats.Count, "The deciding beat and the end beat; the scratch on unit 1 never happens.");
        Assert.AreEqual(100, session.State.GetEntity<IReadOnlyUnitState>(1).Health);
        Assert.AreEqual(3, session.EventLog.Count);
        Assert.AreEqual(3, session.ActionLog.Last().EventCount);
    }

    // ---------- sandbox: same session, no win condition ----------

    [Test]
    public void NoVictory_Lets_The_Last_Enemy_Die_Without_Ending_The_Match()
    {
        var session = NewSession(new NoVictory());

        session.Handle(Nuke(2));
        session.Handle(Nuke(3));

        Assert.AreEqual(MatchStatus.InProgress, session.Status);
        Assert.IsEmpty(session.EventLog.Where(r => r.Event is MatchEndedEvent));
        Assert.IsInstanceOf<GameResult.Accepted>(session.Handle(new EndTurnAction(1)));
    }
}
