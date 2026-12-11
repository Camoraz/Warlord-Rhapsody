using System;
using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Presentation.Input;

public class AbilityInputFactoryTests : InputTestBase
{
    private sealed class UnmappedStep : AbilityStep { }

    private AbilityExecutionContext abilityContext;

    [SetUp]
    public void SetUp()
    {
        var steps = new List<AbilityStep>
        {
            new SelectEnemyStep { range = new RangeDefinition(1, 2) },
            new SelectTileStep { range = new RangeDefinition(1, 1) },
        };
        abilityContext = new AbilityExecutionContext(state, 1, 1, null, null, steps);
    }

    [Test]
    public void SelectEnemyStep_Maps_To_SelectEnemyState()
    {
        var result = AbilityInputFactory.CreateState(ctx, abilityContext, new SelectEnemyStep(), () => { });

        Assert.IsInstanceOf<SelectEnemyState>(result);
    }

    [Test]
    public void SelectTileStep_Maps_To_SelectTileState()
    {
        var result = AbilityInputFactory.CreateState(ctx, abilityContext, new SelectTileStep(), () => { });

        Assert.IsInstanceOf<SelectTileState>(result);
    }

    [Test]
    public void Created_Enemy_State_Writes_To_The_Steps_Output_Key()
    {
        var step = new SelectEnemyStep { outputKey = "victim", range = new RangeDefinition(1, 2) };
        var steps = new List<AbilityStep> { step };
        var context = new AbilityExecutionContext(state, 1, 1, null, null, steps);
        var created = AbilityInputFactory.CreateState(ctx, context, step, () => { });

        created.Enter();
        created.OnClickTile(EnemyPos);

        Assert.AreEqual(2, context.GetUnit("victim"));
    }

    [Test]
    public void Created_Tile_State_Writes_To_The_Steps_Output_Key()
    {
        var step = new SelectTileStep { outputKey = "landing" };
        var created = AbilityInputFactory.CreateState(ctx, abilityContext, step, () => { });

        created.OnClickTile(FreeTile);

        Assert.AreEqual(FreeTile, abilityContext.GetTile("landing"));
    }

    [Test]
    public void Created_State_Invokes_The_Completion_Callback()
    {
        int completed = 0;
        var created = AbilityInputFactory.CreateState(ctx, abilityContext, new SelectTileStep(), () => completed++);

        created.OnClickTile(FreeTile);

        Assert.AreEqual(1, completed);
    }

    [Test]
    public void Unmapped_Step_Type_Throws_With_The_Type_Name()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            AbilityInputFactory.CreateState(ctx, abilityContext, new UnmappedStep(), () => { }));

        StringAssert.Contains(nameof(UnmappedStep), ex.Message);
    }
}
