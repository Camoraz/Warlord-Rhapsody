using System.Diagnostics.CodeAnalysis;
using System;
using UnityEngine.InputSystem;
using UnityEngine;
using WarlordRhapsody.Application;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    [ExcludeFromCodeCoverage]
    public class TileInputController : MonoBehaviour, IInputController
    {
        [SerializeField] private TileRaycaster raycaster;
    
        //private ILocalView view;
        private InputStateMachine stateMachine;
        private InputContext context;

        private HexCoord? lastTile;

        // INPUT SYSTEM
        private InputSystem_Actions controls;
        private InputAction selectClickAction;
        private InputAction rotateClickAction;
        private InputAction cursorAction;
        private InputAction abilityAction;

        private Vector2 cursorScreenPos;

        // CLICK vs DRAG (SELECT)
        private bool isPressing;
        private Vector2 pressStartPos;
        private float pressStartTime;

        // CLICK vs DRAG (ROTATE)
        private bool isRotatePressing;
        private Vector2 rotatePressStartPos;
        private float rotatePressStartTime;

        [SerializeField] private float dragThreshold = 10f;      // pixels
        [SerializeField] private float maxClickDuration = 0.25f; // seconds

        private void Awake()
        {
            controls = new InputSystem_Actions();

            var map = controls.WorldCursor;

            selectClickAction = map.SelectionClick;
            rotateClickAction = map.RotateClick;
            cursorAction = map.Cursor;

            abilityAction = map.ClickAbility;
        }

        void OnEnable()
        {
            controls.Enable();

            // SELECT
            selectClickAction.started += OnPressStarted;
            selectClickAction.canceled += OnPressCanceled;

            // ROTATE
            rotateClickAction.started += OnRotatePressStarted;
            rotateClickAction.canceled += OnRotatePressCanceled;

            // ABILITY
            abilityAction.performed += OnAbilityPerformed;
        }

        void OnDisable()
        {
            // SELECT
            selectClickAction.started -= OnPressStarted;
            selectClickAction.canceled -= OnPressCanceled;

            // ROTATE
            rotateClickAction.started -= OnRotatePressStarted;
            rotateClickAction.canceled -= OnRotatePressCanceled;

            abilityAction.performed -= OnAbilityPerformed;

            controls.Disable();
        }

        public void Initialize(
            IGameAuthority authority,
            Func<IReadOnlyGameState> clientState,
            ILocalView localView,
            int localPlayerId
        )
        {
            //this.view = localView;

            // 1. Instantiate the state machine runtime object first
            stateMachine = new InputStateMachine();

            // 2. Build and store the context so we can reuse it later
            context = new InputContext(
                clientState,
                authority.SubmitAction,
                localView,
                stateMachine.SetState,
                localPlayerId: localPlayerId
            );

            stateMachine.Initialize(context, new InputIdleState(context));
        }

        // --- IInputController Implementation (Encapsulated Input Logic) ---

        public void SelectUnit(int unitId)
        {
            stateMachine.SetState(new InputSelectionState(context, unitId));
        }

        public void ResetToIdle()
        {
            stateMachine.SetState(new InputIdleState(context));
        }

        // --- Update & Input Processing ---

        void Update()
        {
            cursorScreenPos = cursorAction.ReadValue<Vector2>();

            var tile = raycaster.CurrentTilePos;

            if (tile != lastTile)
            {
                stateMachine.Hover(tile);
                lastTile = tile;
            }
        }

        private void OnPressStarted(InputAction.CallbackContext ctx)
        {
            isPressing = true;
            pressStartPos = cursorScreenPos;
            pressStartTime = Time.time;
        }

        private void OnPressCanceled(InputAction.CallbackContext ctx)
        {
            if (!isPressing)
                return;

            isPressing = false;

            float distance = Vector2.Distance(pressStartPos, cursorScreenPos);
            float duration = Time.time - pressStartTime;

            if (distance <= dragThreshold && duration <= maxClickDuration)
            {
                var tile = raycaster.CurrentTilePos;
                stateMachine.Click(tile);
            }
        }

        private void OnRotatePressStarted(InputAction.CallbackContext ctx)
        {
            isRotatePressing = true;
            rotatePressStartPos = cursorScreenPos;
            rotatePressStartTime = Time.time;
        }

        private void OnRotatePressCanceled(InputAction.CallbackContext ctx)
        {
            if (!isRotatePressing)
                return;

            isRotatePressing = false;

            float distance = Vector2.Distance(rotatePressStartPos, cursorScreenPos);
            float duration = Time.time - rotatePressStartTime;

            if (distance <= dragThreshold && duration <= maxClickDuration)
            {
                var tile = raycaster.CurrentTilePos;
                stateMachine.CancelClick(tile);
            }
        }

        private void OnAbilityPerformed(InputAction.CallbackContext ctx)
        {
            // Read the float value modified by the scale processor and round it to an integer (1-9)
            int abilityNumber = Mathf.RoundToInt(ctx.ReadValue<float>());
        
            // Call your method on the state machine
            stateMachine.ClickAbility(abilityNumber);
        }
    }
}
