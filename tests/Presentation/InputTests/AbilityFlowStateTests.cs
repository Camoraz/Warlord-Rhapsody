using System.Collections.Generic;
using System.Linq;
using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Presentation.Input;

/// <summary>
/// AbilityFlowState walks an ability's steps in order (select enemy, then select tile) and
/// dispatches a CastAbilityAction once every step has produced its value.
/// </summary>
public class AbilityFlowStateTests : InputTestBase
{
    private AbilityDefinition smite;

    [SetUp]
    public void SetUp() => smite = MakeSmite();

    private AbilityFlowState StartFlow(AbilityDefinition ability = null, int casterId = 1)
    {
        var flow = new AbilityFlowState(ctx, ability ?? smite, casterId);
        flow.Enter();
        return flow;
    }

    private CastAbilityAction Cast() => dispatched.OfType<CastAbilityAction>().Single();

    #region Enter

    [Test]
    public void Enter_Starts_The_First_Step()
    {
        StartFlow();

        view.Received(1).LockCameraUnit(1);
        Assert.IsTrue(lastAttackTargets.Contains(EnemyPos));
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void Enter_With_No_Steps_Casts_Immediately_And_Goes_Idle()
    {
        var instant = MakeAbility("instant", new List<AbilityStep>(), new List<AbilityOutcome>());

        StartFlow(instant);

        Assert.AreEqual("instant", Cast().AbilityId);
        Assert.IsEmpty(Cast().Units);
        Assert.IsEmpty(Cast().Tiles);
        LastTransition<InputIdleState>();
    }

    #endregion

    #region Stepping through

    [Test]
    public void Completing_A_Step_Exits_It_And_Starts_The_Next_One()
    {
        var flow = StartFlow();
        view.ClearReceivedCalls();

        flow.OnClickTile(EnemyPos);

        view.Received(1).ClearRange();                 // enemy step exited
        Assert.IsEmpty(dispatched);                    // tile step still pending
        Assert.IsEmpty(transitions);
    }

    [Test]
    public void Completing_The_Last_Step_Dispatches_The_Cast_And_Goes_Idle()
    {
        var flow = StartFlow();

        flow.OnClickTile(EnemyPos);
        flow.OnClickTile(FreeTile);

        var cast = Cast();
        Assert.AreEqual("smite", cast.AbilityId);
        Assert.AreEqual(1, cast.UnitId);
        Assert.AreEqual(1, cast.PlayerId);
        Assert.AreEqual(2, cast.Units["targetUnit"]);
        Assert.AreEqual(FreeTile, cast.Tiles["targetTile"]);
        LastTransition<InputIdleState>();
    }

    [Test]
    public void Cast_Is_Only_Dispatched_Once()
    {
        var flow = StartFlow();

        flow.OnClickTile(EnemyPos);
        flow.OnClickTile(FreeTile);

        Assert.AreEqual(1, dispatched.Count);
    }

    [Test]
    public void Cast_Uses_The_Selected_Caster()
    {
        // unit 3 is allowed to start the flow from the input side; the authority decides if it may act
        var flow = StartFlow(casterId: 3);

        view.Received(1).LockCameraUnit(3);
        flow.OnClickTile(EnemyPos);
        flow.OnClickTile(FreeTile);

        Assert.AreEqual(3, Cast().UnitId);
    }

    [Test]
    public void Invalid_First_Click_Does_Not_Advance_The_Flow()
    {
        var flow = StartFlow();

        flow.OnClickTile(FarTile); // out of range -> idle, no step completed

        LastTransition<InputIdleState>();
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void Next_Can_Be_Called_Directly_To_Skip_Ahead()
    {
        var flow = StartFlow();

        flow.Next(); // skips the enemy step without a target
        flow.Next(); // skips the tile step

        var cast = Cast();
        Assert.IsEmpty(cast.Units);
        Assert.IsEmpty(cast.Tiles);
    }

    #endregion

    #region Input forwarding

    [Test]
    public void Hover_Is_Forwarded_To_The_Current_Step()
    {
        var flow = StartFlow();

        flow.OnHoverTile(EnemyPos);

        view.Received(1).SetHoverTile(EnemyPos);
        view.Received(1).ShowUnitInfo(Unit(2)); // SelectEnemyState shows info, a plain tile step would not
    }

    [Test]
    public void Input_Before_Enter_Is_Ignored()
    {
        var flow = new AbilityFlowState(ctx, smite, 1);

        Assert.DoesNotThrow(() =>
        {
            flow.OnHoverTile(EnemyPos);
            flow.OnClickTile(EnemyPos);
        });
        Assert.IsEmpty(dispatched);
        Assert.IsEmpty(transitions);
    }

    #endregion

    #region Leaving the flow

    [Test]
    public void ClickOut_Abandons_The_Ability_Without_Casting()
    {
        var flow = StartFlow();

        flow.OnClickOut();

        LastTransition<InputIdleState>();
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void CancelClick_Abandons_The_Ability_Without_Casting()
    {
        var flow = StartFlow();

        flow.OnCancelClick(FreeTile);

        LastTransition<InputIdleState>();
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void Exit_Mid_Flow_Cleans_Up_The_Current_Step()
    {
        var flow = StartFlow();
        view.ClearReceivedCalls();

        flow.Exit();

        view.Received(1).ClearRange();
    }

    [Test]
    public void Exit_Twice_Only_Cleans_Up_Once()
    {
        var flow = StartFlow();
        view.ClearReceivedCalls();

        flow.Exit();
        flow.Exit();

        view.Received(1).ClearRange();
    }

    [Test]
    public void Exit_After_Completion_Does_Not_Touch_The_View()
    {
        var flow = StartFlow();
        flow.OnClickTile(EnemyPos);
        flow.OnClickTile(FreeTile);
        view.ClearReceivedCalls();

        flow.Exit();

        view.DidNotReceive().ClearRange();
    }

    [Test]
    public void Selecting_Another_Ability_While_In_The_Flow_Transitions_To_It()
    {
        var second = MakeAbility("second",
            new List<AbilityStep> { new SelectTileStep { range = new RangeDefinition(1, 1) } },
            new List<AbilityOutcome>());
        InjectAbilities(smite, second);
        GiveAbilities(1, "smite", "second");
        var flow = StartFlow();

        flow.OnClickAbility(2);

        var nextFlow = LastTransition<AbilityFlowState>();
        Assert.AreNotSame(flow, nextFlow);
        Assert.IsEmpty(dispatched);
    }

    #endregion
}
