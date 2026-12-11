using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NSubstitute;
using NUnit.Framework;
using UnityEngine;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Matches.Application;
using WarlordRhapsody.Matches.Domain;

/// <summary>
/// MatchAuthority is the shell around a MatchSession: it forwards actions and delivers the resulting
/// beats (or the rejection) to the listeners. The beats arrive exactly as the session resolved them.
/// </summary>
public class MatchAuthorityTests : TestBase
{
    private static readonly FieldInfo LookupField =
        typeof(AbilityDB).GetField("lookup", BindingFlags.NonPublic | BindingFlags.Static);

    private AbilityDefinition _nuke;
    private MatchSession _session;
    private MatchAuthority _authority;
    private IGameEventSink _player1;
    private IGameEventSink _player2;
    private readonly List<IReadOnlyList<EventBeat>> _received1 = new();

    [SetUp]
    public void SetUp()
    {
        _nuke = ScriptableObject.CreateInstance<AbilityDefinition>();
        _nuke.NameId = "nuke";
        _nuke.Steps = new List<AbilityStep> { new SelectEnemyStep { range = new RangeDefinition(1, 2) } };
        _nuke.Outcomes = new List<AbilityOutcome> { new DamageOutcome { attack = new AttackDefinition(200, 0f) } };
        LookupField.SetValue(null, new Dictionary<string, AbilityDefinition> { ["nuke"] = _nuke });

        // P1 (team 0): unit 1 at (0,0). P2 (team 1): unit 2 at (1,0). P1 acts first.
        var state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .AddPlayer(1, teamId: 0)
            .AddPlayer(2, teamId: 1)
            .AddUnit("test", playerId: 1, position: new(0, 0), unitId: 1)
            .AddUnit("test", playerId: 2, position: new(1, 0), unitId: 2)
            .Build();
        state.CurrentPlayerId = 1;

        var config = new MatchConfiguration(
            MatchId.New(), new ModeId("duel"), new MapId("test-map"), 0,
            new[]
            {
                new SeatAssignment(new AccountId("a"), 1, 0, "A"),
                new SeatAssignment(new AccountId("b"), 2, 1, "B"),
            });

        _session = new MatchSession(config, state);
        _session.Start();
        _authority = new MatchAuthority(_session);

        _player1 = Substitute.For<IGameEventSink>();
        _player1.When(l => l.OnBeats(Arg.Any<IReadOnlyList<EventBeat>>()))
            .Do(ci => _received1.Add(ci.Arg<IReadOnlyList<EventBeat>>()));
        _player2 = Substitute.For<IGameEventSink>();

        _authority.RegisterListener(1, _player1);
        _authority.RegisterListener(2, _player2);
    }

    public override void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(_nuke);
        LookupField.SetValue(null, null);
        _received1.Clear();
        base.TearDown();
    }

    private static CastAbilityAction Nuke() =>
        new(1, 1, "nuke", new Dictionary<string, int> { ["targetUnit"] = 2 }, null);

    [Test]
    public void An_Accepted_Action_Delivers_Its_Beats_To_Every_Listener()
    {
        _authority.SubmitAction(new EndTurnAction(1));

        _player1.Received(1).OnBeats(Arg.Is<IReadOnlyList<EventBeat>>(b =>
            b.Count == 1 && b[0].Events.Single() is TurnEndedEvent));
        _player2.Received(1).OnBeats(Arg.Is<IReadOnlyList<EventBeat>>(b =>
            b.Count == 1 && b[0].Events.Single() is TurnEndedEvent));
    }

    [Test]
    public void A_Rejected_Action_Is_Reported_Only_To_Its_Submitter()
    {
        _authority.SubmitAction(new EndTurnAction(2)); // not player 2's turn

        _player2.Received(1).OnActionRejected(Arg.Any<GameError>());
        _player1.DidNotReceive().OnActionRejected(Arg.Any<GameError>());
        _player1.DidNotReceive().OnBeats(Arg.Any<IReadOnlyList<EventBeat>>());
        _player2.DidNotReceive().OnBeats(Arg.Any<IReadOnlyList<EventBeat>>());
    }

    [Test]
    public void The_Beat_That_Decides_The_Match_And_The_End_Beat_Arrive_In_One_Delivery()
    {
        _authority.SubmitAction(Nuke());

        Assert.AreEqual(1, _received1.Count, "One action, one delivery.");
        var beats = _received1[0];
        Assert.AreEqual(2, beats.Count);
        CollectionAssert.AreEqual(
            new[] { typeof(UnitDamagedEvent), typeof(UnitDiedEvent) },
            beats[0].Events.Select(e => e.GetType()));
        Assert.IsInstanceOf<MatchEndedEvent>(beats[1].Events.Single());
        Assert.AreEqual(MatchStatus.Finished, _session.Status);
    }

    [Test]
    public void Actions_After_The_End_Are_Rejected_To_The_Submitter()
    {
        _authority.SubmitAction(Nuke());
        _received1.Clear();
        _player1.ClearReceivedCalls();

        _authority.SubmitAction(new EndTurnAction(1));

        _player1.Received(1).OnActionRejected(Arg.Is<GameError>(e => e is MatchNotInProgressError));
        Assert.IsEmpty(_received1);
    }

    [Test]
    public void Registering_An_Unknown_Player_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => _authority.RegisterListener(99, _player1));
    }
}
