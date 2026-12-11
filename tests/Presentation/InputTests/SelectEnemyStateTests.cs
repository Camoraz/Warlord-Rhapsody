using System;
using System.Collections.Generic;
using System.Linq;
using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Presentation.Input;

/// <summary>
/// SelectEnemyState, and through it the shared behaviour of AbilityStepStateBase.
/// The step allows targets 1-2 tiles from the caster at (0,0).
/// </summary>
public class SelectEnemyStateTests : InputTestBase
{
    private const string Key = "targetUnit";

    private AbilityExecutionContext abilityContext;
    private SelectEnemyState sut;
    private int completed;

    [SetUp]
    public void SetUp()
    {
        var steps = new List<AbilityStep> { new SelectEnemyStep { range = new RangeDefinition(1, 2) } };
        abilityContext = new AbilityExecutionContext(state, 1, 1, null, null, steps);
        completed = 0;
        sut = new SelectEnemyState(ctx, abilityContext, Key, () => completed++);
    }

    #region Enter / Exit

    [Test]
    public void Enter_Locks_Camera_On_The_Caster()
    {
        sut.Enter();

        view.Received(1).LockCameraUnit(1);
    }

    [Test]
    public void Enter_Highlights_Every_Tile_In_Range()
    {
        sut.Enter();

        var expected = new HashSet<HexCoord>(CasterPos.GetCoordsInRange(1, 2));
        Assert.IsTrue(expected.SetEquals(lastAttackTiles));
        Assert.IsFalse(lastAttackTiles.Contains(CasterPos), "min range excludes the caster's own tile");
    }

    [Test]
    public void Enter_Marks_Only_Enemy_Units_As_Valid_Targets()
    {
        sut.Enter();

        Assert.AreEqual(new[] { EnemyPos }, lastAttackTargets.ToArray());
        Assert.IsFalse(lastAttackTargets.Contains(AllyPos));
    }

    [Test]
    public void Enter_Twice_Does_Not_Accumulate_Stale_Tiles()
    {
        sut.Enter();
        int firstCount = lastAttackTiles.Count;

        sut.Enter();

        Assert.AreEqual(firstCount, lastAttackTiles.Count);
    }

    [Test]
    public void Enter_Without_A_Range_For_The_Key_Is_A_Configuration_Error()
    {
        var misconfigured = new SelectEnemyState(ctx, abilityContext, "someOtherKey", () => { });

        Assert.Throws<KeyNotFoundException>(() => misconfigured.Enter());
    }

    [Test]
    public void Exit_Clears_The_Range_Display()
    {
        sut.Enter();

        sut.Exit();

        view.Received(1).ClearRange();
    }

    #endregion

    #region Click tile

    [Test]
    public void Click_Enemy_In_Range_Stores_Target_And_Completes_The_Step()
    {
        sut.Enter();

        sut.OnClickTile(EnemyPos);

        Assert.IsTrue(abilityContext.TryGetUnit(Key, out int target));
        Assert.AreEqual(2, target);
        Assert.AreEqual(1, completed);
        Assert.IsEmpty(transitions);
    }

    [Test]
    public void Click_Enemy_Without_A_Completion_Callback_Does_Not_Throw()
    {
        var noCallback = new SelectEnemyState(ctx, abilityContext, Key, null);
        noCallback.Enter();

        Assert.DoesNotThrow(() => noCallback.OnClickTile(EnemyPos));
        Assert.IsTrue(abilityContext.TryGetUnit(Key, out _));
    }

    [Test]
    public void Click_Tile_Out_Of_Range_Returns_To_Idle()
    {
        sut.Enter();

        sut.OnClickTile(FarTile);

        LastTransition<InputIdleState>();
        Assert.AreEqual(0, completed);
        Assert.IsFalse(abilityContext.TryGetUnit(Key, out _));
    }

    [Test]
    public void Click_Empty_Tile_In_Range_Cancels_Back_To_The_Casters_Selection()
    {
        sut.Enter();

        sut.OnClickTile(FreeTile);

        var selection = LastTransition<InputSelectionState>();
        view.ClearReceivedCalls();
        selection.Enter();
        view.Received(1).SetSelectHighlight(CasterPos);
        Assert.AreEqual(0, completed);
    }

    [Test]
    public void Click_Friendly_Unit_In_Range_Switches_Selection_To_That_Unit()
    {
        sut.Enter();

        sut.OnClickTile(AllyPos);

        var selection = LastTransition<InputSelectionState>();
        view.ClearReceivedCalls();
        selection.Enter();
        view.Received(1).SetSelectHighlight(AllyPos);
        Assert.AreEqual(0, completed);
        Assert.IsFalse(abilityContext.TryGetUnit(Key, out _), "a friendly unit must not become the target");
    }

    #endregion

    #region Hover / cancel / misc

    [Test]
    public void Hover_Tile_Updates_Highlight()
    {
        sut.Enter();

        sut.OnHoverTile(FreeTile);

        view.Received(1).SetHoverTile(FreeTile);
        view.DidNotReceive().ShowUnitInfo(Arg.Any<IReadOnlyUnitState>());
    }

    [Test]
    public void Hover_Unit_Tile_Also_Shows_Unit_Info()
    {
        sut.Enter();

        sut.OnHoverTile(EnemyPos);

        view.Received(1).SetHoverTile(EnemyPos);
        view.Received(1).ShowUnitInfo(Unit(2));
    }

    [Test]
    public void Hover_Off_Map_Does_Nothing()
    {
        sut.Enter();
        view.ClearReceivedCalls();

        sut.OnHoverTile(null);

        Assert.IsEmpty(view.ReceivedCalls());
    }

    [Test]
    public void ClickOut_Returns_To_Idle()
    {
        sut.Enter();

        sut.OnClickOut();

        LastTransition<InputIdleState>();
    }

    [Test]
    public void CancelClick_Goes_Back_To_The_Casters_Selection_Not_Idle()
    {
        sut.Enter();

        sut.OnCancelClick(EnemyPos);

        LastTransition<InputSelectionState>();
    }

    [Test]
    public void ClickAbility_While_Choosing_A_Target_Is_Ignored()
    {
        sut.Enter();

        Assert.DoesNotThrow(() => sut.OnClickAbility(2));
        Assert.IsEmpty(transitions);
        Assert.AreEqual(0, completed);
    }

    #endregion
}
