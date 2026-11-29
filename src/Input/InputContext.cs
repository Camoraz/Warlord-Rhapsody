/// <summary>
/// Context wrapper to give to state machine.
/// </summary>

using System;
using UnityEngine;

public class InputContext
{
    public int LocalPlayerId;

    public Func<GameState> GetState { get; }
    public Action<GameAction> DispatchAction { get; }

    // UI / visuals
    public ILocalView View { get; }

    // Change UI state
    public Action<IInputState> SetInputState;

    public InputContext(
        Func<GameState> getState,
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
