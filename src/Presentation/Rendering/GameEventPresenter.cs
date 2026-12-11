/// <summary>
/// Receives visual events and shows them on screen (eg. unit spawn, move, attack...).
/// </summary>
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Presentation.Input;
using WarlordRhapsody.Presentation.UI;

namespace WarlordRhapsody.Presentation.Rendering
{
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

        private readonly Queue<EventBeat> beatQueue = new();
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

        public void OnBeats(IReadOnlyList<EventBeat> beats)
        {
            // enqueue all incoming beats
            foreach (var beat in beats)
                beatQueue.Enqueue(beat);

            // start processing if not already running
            processingRoutine ??= StartCoroutine(ProcessBeats());
        }

        public void OnActionRejected(GameError error)
        {
            // A rejection changes nothing in the game, so it bypasses the event queue.
            Debug.Log($"ACTION REJECTED: {error}");
        }

        private IEnumerator ProcessBeats()
        {
            while (beatQueue.Count > 0)
            {
                var beat = beatQueue.Dequeue();

                yield return HandleBeat(beat);
            }

            processingRoutine = null;
        }

        /// <summary>
        /// The events of a beat happen at the same instant: all of them start together, in
        /// order, and the beat is over when the slowest one has finished. The next beat only
        /// starts after that.
        /// </summary>
        private IEnumerator HandleBeat(EventBeat beat)
        {
            int running = 0;

            foreach (var e in beat.Events)
            {
                running++;
                StartCoroutine(RunEvent(e, () => running--));
            }

            while (running > 0)
                yield return null;
        }

        private IEnumerator RunEvent(GameEvent e, Action onFinished)
        {
            try
            {
                yield return HandleEvent(e);
            }
            finally
            {
                // Also on an exception, otherwise one failing event would stall the whole queue.
                onFinished();
            }
        }

        private IEnumerator HandleEvent(GameEvent e)
        {
            switch (e)
            {
                case UnitSpawnedEvent spawn:
                    unitSystem.OnSpawn(spawn);
                    yield break;

                case UnitMovedEvent move:
                    //Debug.Log($"UNIT MOVES");
                    // IMPORTANT: movement should yield until animation finishes
                    yield return unitSystem.OnMove(move);
                    InputController?.SelectUnit(move.UnitId);
                    //Debug.Log($"UNIT FINISHED MOVING");
                    yield break;

                case UnitDamagedEvent damage:
                {
                    Debug.Log($"UNIT {damage.TargetUnitId} took {damage.DamageAmount} damage.");
                    // The client state already contains the whole batch, so a unit killed by this
                    // hit is no longer in it: it has no health left.
                    int healthLeft = getState().TryGetEntity<IReadOnlyUnitState>(damage.TargetUnitId, out var damagedUnit)
                        ? damagedUnit.Health
                        : 0;
                    unitSystem.OnDamage(damage, healthLeft);
                    yield break;
                }

                case UnitDiedEvent died:
                {
                    Debug.Log($"UNIT {died.UnitId} died.");
                    yield return unitSystem.OnDeath(died);

                    // The turn-order bar was built from the last TurnEndedEvent and still lists the dead unit.
                    var current = getState();
                    UISystem.SetQueue(current.UnitQueue
                        .Select(id => current.GetEntity<IReadOnlyUnitState>(id))
                        .ToList());
                    yield break;
                }

                case MatchEndedEvent ended:
                {
                    InputController?.ResetToIdle();

                    var finalState = getState();
                    bool won = !ended.IsDraw
                        && finalState.HasPlayer(localPlayerId)
                        && finalState.GetTeam(localPlayerId) == ended.WinningTeamId;

                    UISystem.ShowMatchResult(ended.IsDraw ? "Draw" : won ? "Victory" : "Defeat");
                    yield break;
                }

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
}
