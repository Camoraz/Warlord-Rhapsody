using System;
using System.Collections.Generic;
using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Presentation.Input;

public class SelectTileStateTests : InputTestBase
{
    private const string Key = "targetTile";

    private AbilityExecutionContext abilityContext;
    private int completed;

    [SetUp]
    public void SetUp()
    {
        abilityContext = new AbilityExecutionContext(playerId: 1, unitId: 1);
        completed = 0;
    }

    private SelectTileState Make(Action onComplete) => new(ctx, abilityContext, Key, onComplete);

    [Test]
    public void Click_Stores_The_Tile_Under_The_Key_And_Completes_The_Step()
    {
        var sut = Make(() => completed++);

        sut.OnClickTile(FreeTile);

        Assert.IsTrue(abilityContext.TryGetTile(Key, out var tile));
        Assert.AreEqual(FreeTile, tile);
        Assert.AreEqual(1, completed);
    }

    [Test]
    public void Clicking_Again_Overwrites_The_Previous_Tile()
    {
        var sut = Make(() => completed++);

        sut.OnClickTile(FreeTile);
        sut.OnClickTile(FarTile);

        Assert.AreEqual(FarTile, abilityContext.GetTile(Key));
        Assert.AreEqual(2, completed);
    }

    [Test]
    public void Click_Without_A_Completion_Callback_Does_Not_Throw()
    {
        var sut = Make(null);

        Assert.DoesNotThrow(() => sut.OnClickTile(FreeTile));
        Assert.AreEqual(FreeTile, abilityContext.GetTile(Key));
    }

    [Test]
    public void Hover_Highlights_The_Tile()
    {
        Make(() => completed++).OnHoverTile(FreeTile);

        view.Received(1).SetHoverTile(FreeTile);
        Assert.AreEqual(0, completed);
    }

    [Test]
    public void ClickOut_And_Cancel_Go_Back_To_Idle()
    {
        var sut = Make(() => completed++);

        sut.OnClickOut();
        sut.OnCancelClick(FreeTile);

        Assert.AreEqual(2, transitions.Count);
        Assert.IsTrue(transitions.TrueForAll(t => t is InputIdleState));
        Assert.IsFalse(abilityContext.TryGetTile(Key, out _));
        Assert.AreEqual(0, completed);
    }
}
