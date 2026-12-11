using System;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    public class SelectTileState : InputStateBase
    {
        private readonly AbilityExecutionContext runtime;
        private readonly string key;
        private readonly Action onComplete;

        public SelectTileState(InputContext ctx, AbilityExecutionContext runtime, string key, Action onComplete) : base(ctx)
        {
            this.runtime = runtime;
            this.key = key;
            this.onComplete = onComplete;
        }

        public override void OnClickTile(HexCoord tile)
        {
            runtime.SetTile(key, tile);
            onComplete?.Invoke(); // <-- Cleanly trigger the next step
        }
    }
}
