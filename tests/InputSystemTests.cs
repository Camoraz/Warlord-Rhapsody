using System.Collections.Generic;
using NUnit.Framework;
using NSubstitute;

public class InputSystemTests : TestBase
{
    private GameState state;
    private ILocalView mockView;
    private IGameAuthority mockAuthority;
    private InputContext context;
    private InputStateMachine stateMachine;
    private UnitState testUnit;
    private UnitState enemyUnit;

    [SetUp]
    public void SetUp()
    {
        state = GameStateFactory.CreateScenario()
            .WithMapSize(5, 5)
            .WithTurn(1)
            .WithQueue(1, 2)
            .AddPlayer(playerId: 1)
            .AddPlayer(playerId: 2)
            .AddUnit("friendly_infantry", playerId: 1, position: new(0, 0), unitId: 1, speed: 5)
            .AddUnit("enemy_infantry", playerId: 2, position: new(1, 0), unitId: 2, speed: 5)
            .Build();

        testUnit = state.GetEntity<UnitState>(1);
        enemyUnit = state.GetEntity<UnitState>(2);

        mockView = Substitute.For<ILocalView>();
        mockAuthority = Substitute.For<IGameAuthority>();

        stateMachine = new InputStateMachine();
        context = new InputContext(
            () => state,
            mockAuthority.SubmitAction,
            mockView,
            stateMachine.SetState,
            1
        );

        stateMachine.Initialize(context, new InputIdleState(context));
    }

    #region InputStateMachine Tests

    [Test]
    public void StateMachine_Initializes_Correctly()
    {
        Assert.AreEqual(context, stateMachine.Context);
    }

    [Test]
    public void StateMachine_Transitions_Between_States_Invoking_Lifecycle()
    {
        var idleState = new InputIdleState(context);
        var selectionState = new InputSelectionState(context, 1);

        stateMachine.Initialize(context, idleState);
        stateMachine.SetState(selectionState);

        mockView.Received().SetSelectHighlight(testUnit.Position);
    }

    #endregion

    #region InputIdleState Tests

    [Test]
    public void IdleState_Hover_Empty_Tile_Sets_Hover_And_Hides_Info()
    {
        var emptyCoord = new HexCoord(4, 4);
        stateMachine.Hover(emptyCoord);

        mockView.Received().SetHoverTile(emptyCoord);
        mockView.Received().HideUnitInfo();
    }

    [Test]
    public void IdleState_Hover_Unit_Tile_Shows_Unit_Info()
    {
        var unitCoord = testUnit.Position;
        stateMachine.Hover(unitCoord);

        mockView.Received().SetHoverTile(unitCoord);
        mockView.Received().ShowUnitInfo(testUnit);
    }

    [Test]
    public void IdleState_Click_Unit_Transitions_To_Selection_State()
    {
        stateMachine.Click(testUnit.Position);

        // Verify selection state initialized by checking if camera was locked or unit was highlighted
        mockView.Received().SetSelectHighlight(testUnit.Position);
        mockView.Received().LockCameraUnit(testUnit.Id);
    }

    [Test]
    public void IdleState_Click_Empty_Tile_Does_Not_Change_State()
    {
        var emptyCoord = new HexCoord(4, 4);
        stateMachine.Click(emptyCoord);

        // Should not trigger selection highlights
        mockView.DidNotReceive().SetSelectHighlight(Arg.Any<HexCoord>());
    }

    #endregion

    #region InputSelectionState Tests

    [Test]
    public void SelectionState_Enter_Highlights_Position_And_Locks_Camera()
    {
        stateMachine.SetState(new InputSelectionState(context, 1));

        mockView.Received().SetSelectHighlight(testUnit.Position);
        mockView.Received().LockCameraUnit(1);
        mockView.Received().ShowUnitInfo(testUnit);
        mockView.Received().SetMovementRange(Arg.Any<MovementMap>());
    }

    [Test]
    public void SelectionState_Exit_Cleans_Up_Highlights_And_Map()
    {
        stateMachine.SetState(new InputSelectionState(context, 1));
        stateMachine.SetState(new InputIdleState(context)); // Trigger exit

        mockView.Received().HideUnitInfo();
        mockView.Received().ClearRange();
        mockView.Received().ClearSelectHighlight(testUnit.Position);
    }

    [Test]
    public void SelectionState_Click_Same_Unit_Deselects_To_Idle()
    {
        stateMachine.SetState(new InputSelectionState(context, 1));
        
        // Click the same unit again to deselect
        stateMachine.Click(testUnit.Position);

        // Verify it returned to idle by checking cleanup calls or interactions
        mockView.Received().ClearSelectHighlight(testUnit.Position);
    }

    [Test]
    public void SelectionState_Click_Other_Unit_Switches_Selection()
    {
        stateMachine.SetState(new InputSelectionState(context, 1));

        // Click enemy unit at (1, 0)
        stateMachine.Click(enemyUnit.Position);

        // Should clear previous highlight and select new unit
        mockView.Received().ClearSelectHighlight(testUnit.Position);
        mockView.Received().SetSelectHighlight(enemyUnit.Position);
        mockView.Received().LockCameraUnit(2);
    }

    [Test]
    public void SelectionState_Cancel_Click_Removes_Camera_Lock_And_Returns_Idle()
    {
        stateMachine.SetState(new InputSelectionState(context, 1));

        stateMachine.CancelClick(testUnit.Position);

        mockView.Received().RemoveCameraLock();
        mockView.Received().ClearSelectHighlight(testUnit.Position);
    }

    #endregion
}
