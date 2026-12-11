using System.Collections.Generic;
using System.Linq;
using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Matches.Application;
using WarlordRhapsody.Matches.Domain;
using WarlordRhapsody.Presentation.Input;

/// <summary>
/// Integration: the real input state machine and states, wired to a real MatchAuthority over a real
/// MatchSession (without a win condition, so these tests stay about input) and the game rules exactly
/// as TileInputController.Initialize wires them. Only the view and the event listeners are mocks. The tests drive the machine the way the controller does
/// (Hover / Click / CancelClick / ClickAbility) and assert on the authoritative game state.
/// </summary>
public class InputToAuthorityIntegrationTests : InputTestBase
{
    private InputStateMachine machine;
    private MatchSession session;
    private MatchAuthority authority;
    private IGameEventSink player1Listener;
    private IGameEventSink player2Listener;

    [SetUp]
    public void SetUp()
    {
        var config = new MatchConfiguration(
            MatchId.New(), new ModeId("test"), new MapId("test-map"), 0,
            new[]
            {
                new SeatAssignment(new AccountId("a"), 1, 0, "A"),
                new SeatAssignment(new AccountId("b"), 2, 1, "B"),
            });

        // The session mutates `state` in place, so the tests can keep asserting on it.
        session = new MatchSession(config, state, victory: new NoVictory());
        session.Start();
        authority = new MatchAuthority(session);
        player1Listener = Substitute.For<IGameEventSink>();
        player2Listener = Substitute.For<IGameEventSink>();
        authority.RegisterListener(1, player1Listener);
        authority.RegisterListener(2, player2Listener);

        machine = new InputStateMachine();
        var context = new InputContext(() => state, authority.SubmitAction, view, machine.SetState, localPlayerId: 1);
        machine.Initialize(context, new InputIdleState(context));
    }

    private void StartSmite()
    {
        var smite = MakeSmite();
        InjectAbilities(smite);
        GiveAbilities(1, "smite");
        machine.Click(CasterPos);
        machine.ClickAbility(1);
    }

    private void AssertNoEventsAndNoRejections()
    {
        player1Listener.DidNotReceive().OnBeats(Arg.Any<IReadOnlyList<EventBeat>>());
        player1Listener.DidNotReceive().OnActionRejected(Arg.Any<GameError>());
        player2Listener.DidNotReceive().OnBeats(Arg.Any<IReadOnlyList<EventBeat>>());
    }

    #region Movement

    [Test]
    public void Select_Active_Unit_Then_Click_Free_Tile_Moves_It()
    {
        machine.Click(CasterPos);
        machine.Click(FreeTile);

        Assert.AreEqual(FreeTile, Unit(1).Position);
        player1Listener.Received(1).OnBeats(Arg.Is<IReadOnlyList<EventBeat>>(beats =>
            beats.Count == 1 && beats[0].Events.OfType<UnitMovedEvent>().Count() == 1));
        player2Listener.Received(1).OnBeats(Arg.Any<IReadOnlyList<EventBeat>>());
    }

    [Test]
    public void Move_Leaves_The_Selection_And_Returns_To_Idle()
    {
        machine.Click(CasterPos);
        machine.Click(FreeTile);

        view.Received().ClearSelectHighlight(CasterPos);

        // Idle again: hovering shows unit info for the unit's new tile and clicking selects it normally.
        view.ClearReceivedCalls();
        machine.Click(FreeTile);
        view.Received(1).SetSelectHighlight(FreeTile);
    }

    [Test]
    public void Moved_Unit_Frees_Its_Old_Tile_And_Occupies_The_New_One()
    {
        machine.Click(CasterPos);
        machine.Click(FreeTile);

        state.TryGetTile(CasterPos, out var oldTile);
        state.TryGetTile(FreeTile, out var newTile);
        Assert.IsEmpty(oldTile.EntityOccupiersIDs);
        CollectionAssert.AreEqual(new[] { 1 }, newTile.EntityOccupiersIDs);
    }

    [Test]
    public void Selecting_An_Enemy_And_Clicking_A_Tile_Does_Not_Move_Anything()
    {
        machine.Click(EnemyPos);
        machine.Click(FreeTile);

        Assert.AreEqual(EnemyPos, Unit(2).Position);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Selecting_A_Unit_Whose_Turn_It_Is_Not_Does_Not_Move_It()
    {
        machine.Click(AllyPos);
        machine.Click(new HexCoord(-1, 1));

        Assert.AreEqual(AllyPos, Unit(3).Position);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Clicking_Outside_The_Movement_Range_Does_Nothing()
    {
        machine.Click(CasterPos);
        machine.Click(OffMapTile);

        Assert.AreEqual(CasterPos, Unit(1).Position);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Click_Out_Deselects_Without_Any_Game_Action()
    {
        machine.Click(CasterPos);
        machine.Click(null);

        view.Received(1).RemoveCameraLock();
        view.Received().ClearSelectHighlight(CasterPos);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Right_Click_Deselects_Without_Any_Game_Action()
    {
        machine.Click(CasterPos);
        machine.CancelClick(FreeTile);

        view.Received(1).RemoveCameraLock();
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Switching_Selection_Between_Units_Cleans_Up_The_Previous_One()
    {
        machine.Click(CasterPos);
        machine.Click(AllyPos);

        Received.InOrder(() =>
        {
            view.SetSelectHighlight(CasterPos);
            view.ClearSelectHighlight(CasterPos);
            view.SetSelectHighlight(AllyPos);
        });
    }

    #endregion

    #region Abilities

    [Test]
    public void Full_Ability_Flow_Damages_The_Target_And_Spawns_A_Unit()
    {
        int healthBefore = Unit(2).Health;
        StartSmite();

        machine.Click(EnemyPos);
        machine.Click(FreeTile);

        Assert.AreEqual(healthBefore - 25, Unit(2).Health);
        state.TryGetTile(FreeTile, out var spawnTile);
        Assert.AreEqual(1, spawnTile.EntityOccupiersIDs.Count);
        Assert.AreEqual(1, state.GetEntity<UnitState>(spawnTile.EntityOccupiersIDs.First()).OwnerId);
        // One cast happens at one instant: the hit and the spawn arrive in the same beat.
        player1Listener.Received(1).OnBeats(Arg.Is<IReadOnlyList<EventBeat>>(beats =>
            beats.Count == 1
            && beats[0].Events.OfType<UnitDamagedEvent>().Count() == 1
            && beats[0].Events.OfType<UnitSpawnedEvent>().Count() == 1));
        player1Listener.DidNotReceive().OnActionRejected(Arg.Any<GameError>());
    }

    [Test]
    public void Ability_Flow_Shows_Targets_Then_Clears_Them_When_Finished()
    {
        StartSmite();
        Assert.IsTrue(lastAttackTargets.Contains(EnemyPos));

        machine.Click(EnemyPos);
        machine.Click(FreeTile);

        view.Received().ClearRange();
    }

    [Test]
    public void After_A_Finished_Ability_The_Machine_Is_Idle_Again()
    {
        StartSmite();
        machine.Click(EnemyPos);
        machine.Click(FreeTile);
        view.ClearReceivedCalls();

        machine.Click(EnemyPos); // idle: selects the (now damaged) enemy

        view.Received(1).SetSelectHighlight(EnemyPos);
    }

    [Test]
    public void Cancelling_The_Ability_Mid_Flow_Casts_Nothing()
    {
        int healthBefore = Unit(2).Health;
        StartSmite();

        machine.Click(EnemyPos);       // target chosen, tile still pending
        machine.CancelClick(FreeTile);

        Assert.AreEqual(healthBefore, Unit(2).Health);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Clicking_Out_Of_Range_While_Targeting_Abandons_The_Ability()
    {
        StartSmite();

        machine.Click(FarTile);

        AssertNoEventsAndNoRejections();
        view.Received().ClearRange();
    }

    [Test]
    public void Clicking_A_Friendly_Unit_While_Targeting_Switches_Selection_Instead_Of_Targeting_It()
    {
        StartSmite();

        machine.Click(AllyPos);

        Assert.AreEqual(100, Unit(3).Health);
        view.Received().SetSelectHighlight(AllyPos);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Clicking_An_Empty_Tile_While_Targeting_Goes_Back_To_The_Casters_Selection()
    {
        StartSmite();
        view.ClearReceivedCalls();

        machine.Click(FreeTile);

        view.Received(1).SetSelectHighlight(CasterPos);
        AssertNoEventsAndNoRejections();
    }

    [Test]
    public void Authority_Rejection_Is_Reported_To_The_Caster_And_Leaves_State_Untouched()
    {
        int healthBefore = Unit(2).Health;
        StartSmite();

        machine.Click(EnemyPos);
        machine.Click(FarTile); // the tile step accepts any tile; the rules reject it (range 1-1)

        player1Listener.Received(1).OnActionRejected(Arg.Any<GameError>());
        player1Listener.DidNotReceive().OnBeats(Arg.Any<IReadOnlyList<EventBeat>>());
        player2Listener.DidNotReceive().OnActionRejected(Arg.Any<GameError>());
        Assert.AreEqual(healthBefore, Unit(2).Health, "a rejected cast must be all-or-nothing");
    }

    [Test]
    public void Casting_Onto_An_Occupied_Tile_Is_Rejected_Without_Applying_The_Damage()
    {
        int healthBefore = Unit(2).Health;
        StartSmite();

        machine.Click(EnemyPos);
        machine.Click(AllyPos); // in range of the tile step but occupied by unit 3

        player1Listener.Received(1).OnActionRejected(Arg.Any<GameError>());
        Assert.AreEqual(healthBefore, Unit(2).Health);
    }

    [Test]
    public void Machine_Recovers_To_Idle_After_A_Rejected_Cast()
    {
        StartSmite();
        machine.Click(EnemyPos);
        machine.Click(FarTile);
        view.ClearReceivedCalls();

        machine.Click(CasterPos);

        view.Received(1).SetSelectHighlight(CasterPos);
    }

    [Test]
    public void Pressing_An_Ability_Key_The_Unit_Does_Not_Have_Does_Nothing()
    {
        GiveAbilities(1, "smite");
        MakeSmite();
        machine.Click(CasterPos);

        machine.ClickAbility(5);

        AssertNoEventsAndNoRejections();
        view.DidNotReceive().SetAttackRange(Arg.Any<ISet<HexCoord>>(), Arg.Any<ISet<HexCoord>>());
    }

    [Test]
    public void Ability_Keys_Do_Nothing_While_Idle()
    {
        Assert.DoesNotThrow(() => machine.ClickAbility(1));
        AssertNoEventsAndNoRejections();
    }

    #endregion

    #region Hover

    [Test]
    public void Hovering_Across_States_Keeps_The_View_In_Sync()
    {
        machine.Hover(EnemyPos);                 // idle
        view.Received(1).ShowUnitInfo(Unit(2));

        machine.Click(CasterPos);                // selection
        machine.Hover(FreeTile);
        view.Received().SetHoverTile(FreeTile);

        machine.Hover(null);                     // cursor left the map
        view.Received().HideUnitInfo();
    }

    #endregion
}
