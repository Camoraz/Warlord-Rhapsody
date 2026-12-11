using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Presentation.Input;

/// <summary>Default behaviour every input state inherits from <see cref="InputStateBase"/>.</summary>
public class InputStateBaseTests : InputTestBase
{
    private sealed class PlainState : InputStateBase
    {
        public PlainState(InputContext ctx) : base(ctx) { }
    }

    private PlainState sut;

    [SetUp]
    public void SetUp() => sut = new PlainState(ctx);

    [Test]
    public void Enter_And_Exit_Do_Nothing_By_Default()
    {
        sut.Enter();
        sut.Exit();

        Assert.IsEmpty(transitions);
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void Hover_On_Tile_Updates_Hover_Highlight()
    {
        sut.OnHoverTile(EnemyPos);

        view.Received(1).SetHoverTile(EnemyPos);
    }

    [Test]
    public void Hover_Off_Map_Leaves_Highlight_Alone()
    {
        sut.OnHoverTile(null);

        view.DidNotReceive().SetHoverTile(Arg.Any<WarlordRhapsody.Gameplay.Domain.HexCoord?>());
    }

    [Test]
    public void ClickTile_Does_Nothing_By_Default()
    {
        sut.OnClickTile(EnemyPos);

        Assert.IsEmpty(transitions);
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void ClickOut_Returns_To_Idle()
    {
        sut.OnClickOut();

        LastTransition<InputIdleState>();
    }

    [Test]
    public void CancelClick_Returns_To_Idle()
    {
        sut.OnCancelClick(EnemyPos);

        LastTransition<InputIdleState>();
    }

    [Test]
    public void ClickAbility_Is_Ignored_By_Default()
    {
        Assert.DoesNotThrow(() => sut.OnClickAbility(2));
        Assert.IsEmpty(transitions);
    }
}
