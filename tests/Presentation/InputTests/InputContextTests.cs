using System.Collections.Generic;
using NSubstitute;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Presentation.Input;

public class InputContextTests
{
    [Test]
    public void GetState_Is_Evaluated_On_Every_Call_So_It_Is_Always_Current()
    {
        var first = Substitute.For<IReadOnlyGameState>();
        var second = Substitute.For<IReadOnlyGameState>();
        var current = first;
        var ctx = new InputContext(() => current, _ => { }, Substitute.For<ILocalView>(), _ => { }, 1);

        Assert.AreSame(first, ctx.GetState());
        current = second;
        Assert.AreSame(second, ctx.GetState());
    }
}
