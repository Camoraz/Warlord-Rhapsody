/// <summary>
/// Receives visual events and shows them on screen (eg. unit spawn, move, attack...).
/// </summary>

#nullable enable

using System.Collections.Generic;
using UnityEngine;
using System.Collections;
using System;
using System.Linq;

public class GameEventPresenter : MonoBehaviour, IGameEventSink
{
    [SerializeField] private UnitViewSystem unitSystem = null!;
    [SerializeField] private GridRendererBase gridRenderer = null!;
    [SerializeField] private UIViewSystem UISystem = null!;
    
    [SerializeField] private MonoBehaviour inputControllerComponent = null!;
    private IInputController? InputController;
    
    private Func<IReadOnlyGameState> getState = null!;
    private int localPlayerId = 1; // Temporarily hardcoded

    private readonly Queue<GameEvent> eventQueue = new();
    private Coroutine? processingRoutine;

    void Awake()
    {
        if (inputControllerComponent != null)
        {
            InputController = inputControllerComponent as IInputController;
            
            if (InputController == null)
            {
                Debug.LogError($"[GameEventPresenter] The assigned component ({inputControllerComponent.GetType().Name}) on GameObject '{inputControllerComponent.gameObject.name}' does not implement IInputController!", this);
            }
        }
        else
        {
            Debug.LogError("[GameEventPresenter] inputControllerComponent is unassigned in the Inspector!", this);
        }
    }

    public void Initialize(Func<IReadOnlyGameState> getState, int localPlayerId = 1)
    {
        this.getState = getState;
        this.localPlayerId = localPlayerId;

        var state = getState();

        gridRenderer.Initialize(state); // Calls through the abstract base class
        unitSystem.Initialize(state);
    }

    public void OnEvents(IReadOnlyList<GameEvent> events)
    {
        // enqueue all incoming events
        foreach (var e in events)
            eventQueue.Enqueue(e);

        // start processing if not already running
        processingRoutine ??= StartCoroutine(ProcessEvents());
    }

    public void OnActionRejected(GameError error)
    {
        // A rejection changes nothing in the game, so it bypasses the event queue.
        Debug.Log($"ACTION REJECTED: {error}");
    }

    private IEnumerator ProcessEvents()
    {
        while (eventQueue.Count > 0)
        {
            var e = eventQueue.Dequeue();

            yield return HandleEvent(e);
        }

        processingRoutine = null;
    }

    private IEnumerator HandleEvent(GameEvent e)
    {
        switch (e)
        {
            case UnitSpawnedEvent spawn:
                unitSystem.OnSpawn(spawn);
                yield break;

            case UnitMovedEvent move:
                Debug.Log($"UNIT MOVES");
                // IMPORTANT: movement should yield until animation finishes
                yield return unitSystem.OnMove(move);
                InputController?.SelectUnit(move.UnitId);
                Debug.Log($"UNIT FINISHED MOVING");
                yield break;

            case UnitDamagedEvent damage:
                Debug.Log($"UNIT {damage.TargetUnitId} took {damage.DamageAmount} damage.");
                var targetUnit = getState().GetEntity<IReadOnlyUnitState>(damage.TargetUnitId);
                unitSystem.OnDamage(damage, targetUnit.Health);
                yield break;

            case TurnEndedEvent turn:
                Debug.Log($"TURN ENDED: {turn}");

                var state = getState();

                var units = turn.UnitQueue
                    .Select(id => state.GetEntity<IReadOnlyUnitState>(id))
                    .Where(u => u != null)
                    .ToList();

                UISystem.SetQueue(units);

                int currUnitId = turn.UnitQueue[0];
                unitSystem.UpdateUnitTurnHighlight(currUnitId);
                
                var activeUnit = state.GetEntity<IReadOnlyUnitState>(currUnitId);
                if (activeUnit != null && activeUnit.OwnerId == localPlayerId)
                {
                    if (InputController == null)
                        Debug.Log("Input controller was null");
                    InputController?.SelectUnit(currUnitId);
                }
                else
                {
                    if (activeUnit != null)
                        Debug.Log("UnitiD: " + activeUnit.OwnerId + " Playerid: " + localPlayerId);
                    else
                        Debug.Log("lock in unit was null");
                    InputController?.ResetToIdle();
                }

                yield break;

            default:
                Debug.Log($"EVENT: {e}");
                yield break;
        }
    }
}