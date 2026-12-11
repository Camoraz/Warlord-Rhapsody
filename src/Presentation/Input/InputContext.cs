/// <summary>
/// Context wrapper to give to state machine.
/// </summary>

using System;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Presentation.Input
{
    public class InputContext
    {
        public int LocalPlayerId;

        public Func<IReadOnlyGameState> GetState { get; } // Always up-to-date query access
        public Action<GameAction> DispatchAction { get; } // How we send actions (local or network, doesn't matter)

        // UI / visuals
        public ILocalView View { get; }

        // Change UI state
        public Action<IInputState> SetInputState;

        public InputContext(
            Func<IReadOnlyGameState> getState,
            Action<GameAction> dispatchAction,
            ILocalView view,
            Action<IInputState> setState,
            int localPlayerId)
        {
            GetState = getState;
            DispatchAction = dispatchAction;
            View = view;
            SetInputState = setState;
            LocalPlayerId = localPlayerId;
        }
    }
}
