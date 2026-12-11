using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Presentation.Input;

public class InputIdleStateTests : InputTestBase
{
    private InputIdleState sut;

    [SetUp]
    public void SetUp() => sut = new InputIdleState(ctx);

    [Test]
    public void Hover_Off_Map_Clears_Hover_And_Does_Not_Query_Units()
    {
        sut.OnHoverTile(null);

        view.Received(1).SetHoverTile(null);
        view.DidNotReceive().ShowUnitInfo(Arg.Any<IReadOnlyUnitState>());
    }

    [Test]
    public void Hover_Tile_Outside_The_Map_Hides_Unit_Info()
    {
        sut.OnHoverTile(OffMapTile);

        view.Received(1).SetHoverTile(OffMapTile);
        view.Received(1).HideUnitInfo();
    }

    [Test]
    public void Hover_Empty_Tile_Hides_Unit_Info()
    {
        sut.OnHoverTile(FreeTile);

        view.Received(1).HideUnitInfo();
        view.DidNotReceive().ShowUnitInfo(Arg.Any<IReadOnlyUnitState>());
    }

    [Test]
    public void Hover_Enemy_Tile_Shows_Enemy_Info()
    {
        sut.OnHoverTile(EnemyPos);

        view.Received(1).ShowUnitInfo(Unit(2));
    }

    [Test]
    public void Click_Own_Unit_Selects_It()
    {
        sut.OnClickTile(CasterPos);

        var selection = LastTransition<InputSelectionState>();
        selection.Enter();
        view.Received(1).SetSelectHighlight(CasterPos);
    }

    [Test]
    public void Click_Enemy_Unit_Selects_It_For_Inspection()
    {
        sut.OnClickTile(EnemyPos);

        var selection = LastTransition<InputSelectionState>();
        selection.Enter();
        view.Received(1).SetSelectHighlight(EnemyPos);
    }

    [Test]
    public void Click_Empty_Tile_Stays_Idle()
    {
        sut.OnClickTile(FreeTile);

        Assert.IsEmpty(transitions);
        Assert.IsEmpty(dispatched);
    }

    [Test]
    public void Click_Tile_Outside_The_Map_Stays_Idle()
    {
        sut.OnClickTile(OffMapTile);

        Assert.IsEmpty(transitions);
    }

    [Test]
    public void ClickOut_And_Cancel_Re_Enter_Idle()
    {
        sut.OnClickOut();
        sut.OnCancelClick(FreeTile);

        Assert.AreEqual(2, transitions.Count);
        Assert.IsInstanceOf<InputIdleState>(transitions[0]);
        Assert.IsInstanceOf<InputIdleState>(transitions[1]);
    }
}
