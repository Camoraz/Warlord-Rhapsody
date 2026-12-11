using System.Linq;
using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Presentation.Input;

public class InputSelectionStateTests : InputTestBase
{
    private InputSelectionState Select(int unitId)
    {
        var selection = new InputSelectionState(ctx, unitId);
        selection.Enter();
        return selection;
    }

    #region Enter / Exit

    [Test]
    public void Enter_Own_Active_Unit_Shows_Movement_Range()
    {
        Select(1);

        view.Received(1).SetSelectHighlight(CasterPos);
        view.Received(1).ShowUnitInfo(Unit(1));
        view.Received(1).LockCameraUnit(1);
        view.Received(1).SetMovementRange(Arg.Is<MovementMap>(m => m != null && m.Nodes.ContainsKey(FreeTile)));
    }

    [Test]
    public void Enter_Enemy_Unit_Shows_No_Movement_Range()
    {
        Select(2);

        view.Received(1).SetSelectHighlight(EnemyPos);
        view.Received(1).ShowUnitInfo(Unit(2));
        view.Received(1).SetMovementRange(null);
    }

    [Test]
    public void Enter_Own_Unit_That_Is_Not_Active_Shows_No_Movement_Range()
    {
        Select(3);

        view.Received(1).SetMovementRange(null);
        view.Received(1).LockCameraUnit(3);
    }

    [Test]
    public void Exit_Removes_Info_Range_And_Highlight_Of_The_Selected_Tile()
    {
        var selection = Select(1);

        selection.Exit();

        view.Received(1).HideUnitInfo();
        view.Received(1).ClearRange();
        view.Received(1).ClearSelectHighlight(CasterPos);
    }

    #endregion

    #region Hover

    [Test]
    public void Hover_Off_Map_Hides_Unit_Info_Only()
    {
        var selection = Select(1);
        view.ClearReceivedCalls();

        selection.OnHoverTile(null);

        view.Received(1).HideUnitInfo();
        view.DidNotReceive().SetHoverTile(Arg.Any<HexCoord?>());
    }

    [Test]
    public void Hover_Unit_Tile_Shows_That_Units_Info()
    {
        var selection = Select(1);

        selection.OnHoverTile(EnemyPos);

        view.Received(1).SetHoverTile(EnemyPos);
        view.Received().ShowUnitInfo(Unit(2));
    }

    [Test]
    public void Hover_Empty_Tile_Shows_Selected_Units_Info_Again()
    {
        var selection = Select(1);
        view.ClearReceivedCalls();

        selection.OnHoverTile(FreeTile);

        view.Received(1).SetHoverTile(FreeTile);
        view.Received(1).ShowUnitInfo(Unit(1));
    }

    #endregion

    #region Click tile

    [Test]
    public void Click_Selected_Unit_Again_Deselects()
    {
        var selection = Select(1);

        selection.OnClickTile(CasterPos);

        LastTransition<InputIdleState>();
    }

    [Test]
    public void Click_Another_Unit_Switches_Selection()
    {
        var selection = Select(1);

        selection.OnClickTile(AllyPos);

        var next = LastTransition<InputSelectionState>();
        view.ClearReceivedCalls();
        next.Enter();
        view.Received(1).SetSelectHighlight(AllyPos);
    }

    [Test]
    public void Click_Reachable_Empty_Tile_Dispatches_Move_And_Goes_Idle()
    {
        var selection = Select(1);

        selection.OnClickTile(FreeTile);

        var move = dispatched.OfType<MoveUnitAction>().Single();
        Assert.AreEqual(1, move.UnitId);
        Assert.AreEqual(CasterPos, move.Path.First());
        Assert.AreEqual(FreeTile, move.Path.Last());
        LastTransition<InputIdleState>();
    }

    [Test]
    public void Click_Unreachable_Tile_Dispatches_Nothing_And_Goes_Idle()
    {
        var selection = Select(1);

        selection.OnClickTile(OffMapTile);

        Assert.IsEmpty(dispatched);
        LastTransition<InputIdleState>();
    }

    [Test]
    public void Click_Empty_Tile_With_Enemy_Selected_Dispatches_Nothing()
    {
        var selection = Select(2);

        selection.OnClickTile(FreeTile);

        Assert.IsEmpty(dispatched);
        LastTransition<InputIdleState>();
    }

    [Test]
    public void Click_Empty_Tile_With_Inactive_Unit_Selected_Dispatches_Nothing()
    {
        var selection = Select(3);

        selection.OnClickTile(FreeTile);

        Assert.IsEmpty(dispatched);
        LastTransition<InputIdleState>();
    }

    #endregion

    #region Abilities

    [Test]
    public void ClickAbility_Zero_Or_Negative_Is_Ignored()
    {
        GiveAbilities(1, "smite");
        var selection = Select(1);

        selection.OnClickAbility(0);
        selection.OnClickAbility(-1);

        Assert.IsEmpty(transitions);
    }

    [Test]
    public void ClickAbility_Beyond_The_Units_Ability_List_Is_Ignored()
    {
        GiveAbilities(1, "smite");
        var selection = Select(1);

        selection.OnClickAbility(2);

        Assert.IsEmpty(transitions);
    }

    [Test]
    public void ClickAbility_On_A_Unit_Without_Abilities_Is_Ignored()
    {
        GiveAbilities(1);
        var selection = Select(1);

        selection.OnClickAbility(1);

        Assert.IsEmpty(transitions);
    }

    [Test]
    public void ClickAbility_Starts_The_Ability_Flow_For_The_Selected_Unit()
    {
        var smite = MakeSmite();
        InjectAbilities(smite);
        GiveAbilities(1, "smite");
        var selection = Select(1);

        selection.OnClickAbility(1);

        var flow = LastTransition<AbilityFlowState>();
        flow.Enter();
        view.Received().LockCameraUnit(1); // first step belongs to the caster
        Assert.IsNotNull(lastAttackTiles);
    }

    [Test]
    public void ClickAbility_Picks_The_Ability_By_One_Based_Position()
    {
        var first = MakeAbility("first", new(), new());
        var second = MakeSmite("second");
        InjectAbilities(first, second);
        GiveAbilities(1, "first", "second");
        var selection = Select(1);

        selection.OnClickAbility(2);

        // "second" has steps, so entering the flow asks for a target; "first" would cast immediately.
        LastTransition<AbilityFlowState>().Enter();
        Assert.IsNotNull(lastAttackTiles);
        Assert.IsEmpty(dispatched);
    }

    #endregion
}
