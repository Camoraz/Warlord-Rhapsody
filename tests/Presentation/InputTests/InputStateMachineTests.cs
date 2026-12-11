using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Presentation.Input;

public class InputStateMachineTests
{
    private InputStateMachine machine;
    private InputContext context;
    private IInputState first;
    private IInputState second;

    [SetUp]
    public void SetUp()
    {
        machine = new InputStateMachine();
        context = new InputContext(() => null, _ => { }, Substitute.For<ILocalView>(), _ => { }, 1);
        first = Substitute.For<IInputState>();
        second = Substitute.For<IInputState>();
    }

    [Test]
    public void Initialize_Enters_Initial_State()
    {
        machine.Initialize(context, first);

        Assert.AreSame(context, machine.Context);
        first.Received(1).Enter();
    }

    [Test]
    public void SetState_Exits_Previous_Before_Entering_Next()
    {
        machine.Initialize(context, first);

        machine.SetState(second);

        Received.InOrder(() =>
        {
            first.Exit();
            second.Enter();
        });
        first.Received(1).Enter(); // only the initial Enter, never re-entered
    }

    [Test]
    public void SetState_To_Same_State_Exits_And_Re_Enters_It()
    {
        machine.Initialize(context, first);

        machine.SetState(first);

        first.Received(1).Exit();
        first.Received(2).Enter();
    }

    [Test]
    public void SetState_With_Null_Exits_Current_And_Later_Input_Is_Ignored()
    {
        machine.Initialize(context, first);
        machine.SetState(null);

        first.Received(1).Exit();
        Assert.DoesNotThrow(() =>
        {
            machine.Hover(new HexCoord(0, 0));
            machine.Click(new HexCoord(0, 0));
            machine.Click(null);
            machine.CancelClick(new HexCoord(0, 0));
            machine.ClickAbility(1);
        });
    }

    [Test]
    public void Input_Before_Initialize_Is_Ignored()
    {
        var uninitialised = new InputStateMachine();

        Assert.DoesNotThrow(() =>
        {
            uninitialised.Hover(new HexCoord(0, 0));
            uninitialised.Click(new HexCoord(0, 0));
            uninitialised.ClickAbility(1);
        });
        Assert.IsNull(uninitialised.Context);
    }

    [Test]
    public void Hover_Forwards_Tile_To_Current_State()
    {
        machine.Initialize(context, first);

        machine.Hover(new HexCoord(2, 1));

        first.Received(1).OnHoverTile(new HexCoord(2, 1));
    }

    [Test]
    public void Hover_Forwards_Null_When_Cursor_Leaves_The_Map()
    {
        machine.Initialize(context, first);

        machine.Hover(null);

        first.Received(1).OnHoverTile(null);
    }

    [Test]
    public void Click_On_Tile_Calls_OnClickTile()
    {
        machine.Initialize(context, first);

        machine.Click(new HexCoord(2, 1));

        first.Received(1).OnClickTile(new HexCoord(2, 1));
        first.DidNotReceive().OnClickOut();
    }

    [Test]
    public void Click_Without_Tile_Calls_OnClickOut()
    {
        machine.Initialize(context, first);

        machine.Click(null);

        first.Received(1).OnClickOut();
        first.DidNotReceive().OnClickTile(Arg.Any<HexCoord>());
    }

    [Test]
    public void CancelClick_On_Tile_Calls_OnCancelClick()
    {
        machine.Initialize(context, first);

        machine.CancelClick(new HexCoord(2, 1));

        first.Received(1).OnCancelClick(new HexCoord(2, 1));
    }

    [Test]
    public void CancelClick_Without_Tile_Is_Ignored()
    {
        machine.Initialize(context, first);

        machine.CancelClick(null);

        first.DidNotReceive().OnCancelClick(Arg.Any<HexCoord?>());
    }

    [Test]
    public void ClickAbility_Forwards_Ability_Number()
    {
        machine.Initialize(context, first);

        machine.ClickAbility(3);

        first.Received(1).OnClickAbility(3);
    }

    [Test]
    public void Input_Goes_To_The_New_State_After_A_Transition()
    {
        machine.Initialize(context, first);
        machine.SetState(second);

        machine.Click(new HexCoord(1, 1));

        second.Received(1).OnClickTile(new HexCoord(1, 1));
        first.DidNotReceive().OnClickTile(Arg.Any<HexCoord>());
    }
}
