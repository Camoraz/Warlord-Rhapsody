using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public class AbilityFlowState : InputStateBase
    {
        private readonly AbilityDefinition ability;
        private readonly AbilityExecutionContext abilityContext;

        private int stepIndex = 0;
        private IInputState currentStepState;

        public AbilityFlowState(InputContext ctx, AbilityDefinition ability, int unitId) : base(ctx)
        {
            this.ability = ability;

            abilityContext = new AbilityExecutionContext(
                state: ctx.GetState(),
                playerId: ctx.LocalPlayerId,
                unitId: unitId,
                units: null,
                tiles: null,
                steps: ability.Steps
            );
        }

        public override void Enter()
        {
            AdvanceStep();
        }

        private void AdvanceStep()
        {
            if (stepIndex >= ability.Steps.Count)
            {
                ctx.DispatchAction(new CastAbilityAction(
                    playerId: abilityContext.PlayerId,
                    unitId: abilityContext.CasterUnitId,
                    abilityId: ability.NameId,
                    units: abilityContext.Units,
                    tiles: abilityContext.Tiles
                ));

                ctx.SetInputState(new InputIdleState(ctx));
                return;
            }

            var stepData = ability.Steps[stepIndex];
        
            currentStepState = AbilityInputFactory.CreateState(ctx, abilityContext, stepData, () => Next());
            currentStepState.Enter();
        }

        public void Next()
        {
            currentStepState?.Exit();
            currentStepState = null; 
        
            stepIndex++;
            AdvanceStep();
        }

        public override void OnHoverTile(HexCoord? tile) => currentStepState?.OnHoverTile(tile);
        public override void OnClickTile(HexCoord tile) => currentStepState?.OnClickTile(tile);
    
        public override void OnCancelClick(HexCoord? tile) => ctx.SetInputState(new InputIdleState(ctx));
        public override void OnClickOut() => ctx.SetInputState(new InputIdleState(ctx));

        public override void Exit()
        {
            currentStepState?.Exit();
            currentStepState = null;
        }
    }
}