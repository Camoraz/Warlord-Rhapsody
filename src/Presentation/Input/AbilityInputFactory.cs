using System;
using WarlordRhapsody.Gameplay.Ability;

namespace WarlordRhapsody.Presentation.Input
{
    public static class AbilityInputFactory
    {
        public static IInputState CreateState(InputContext ctx, AbilityExecutionContext runtime, AbilityStep step, Action onComplete)
        {
            return step switch
            {
                SelectTileStep tileStep => new SelectTileState(ctx, runtime, tileStep.outputKey, onComplete),
                SelectEnemyStep enemyStep => new SelectEnemyState(ctx, runtime, enemyStep.outputKey, onComplete),
                _ => throw new ArgumentException($"No input state mapped for ability step type: {step.GetType().Name}")
            };
        }
    }
}
