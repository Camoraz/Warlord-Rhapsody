using System.Diagnostics.CodeAnalysis;
using UnityEngine.InputSystem;
using UnityEngine;

namespace WarlordRhapsody.Presentation.Input
{
    [ExcludeFromCodeCoverage]
    public class CameraController : MonoBehaviour
    {
        public Transform followTransform;
        public Transform cameraTransform;

        public float normalSpeed = 5f;
        public float fastSpeed = 15f;
        public float movementTime = 5f;
        public float rotationAmount = 120f; // degrees per second

        public float minZoom = 5f;
        public float maxZoom = 30f;

        public float zoomSensitivity = 2f;
        public float movementScale = 1.5f;

    
        private float dragHoldTime = 0f;
        public float dragThreshold = 0.1f;
        private bool isDragging;

        public float detachDuration = 0.4f;

        private Vector3 detachStartPosition;
        private Vector3 detachVelocity;

        private float movementSpeed;

        private Vector3 newPosition;
        private Quaternion newRotation;
        private Vector3 newZoom;

        private Vector3 dragStartPosition;
        private Vector3 dragCurrentPosition;

        private Vector2 rotateStartPosition;
        private Vector2 rotateCurrentPosition;

        private bool isRotating;

        private Camera cam;

        // INPUT SYSTEM
        private InputSystem_Actions controls;

        private InputAction moveAction;
        private InputAction zoomAction;
        private InputAction cursorAction;
        private InputAction selectClickAction;
        private InputAction rotateClickAction;
        private InputAction dragClickAction;
        private InputAction rotateAxisAction;

        private Vector2 cursorPos;

        void Awake()
        {
            cam = Camera.main;

            controls = new InputSystem_Actions();

            var map = controls.WorldCursor;

            moveAction = map.Move;
            zoomAction = map.Zoom;
            cursorAction = map.Cursor;
            selectClickAction = map.SelectionClick;
            rotateClickAction = map.RotateClick;
            dragClickAction = map.DragClick;
            rotateAxisAction = map.RotateButton; // Q/E axis
        }

        void OnEnable()
        {
            controls.Enable();

            dragClickAction.performed += OnDragStart;
            rotateClickAction.performed += OnRotateStart;
            rotateClickAction.canceled += _ => isRotating = false;
        }

        void OnDisable()
        {
            dragClickAction.performed -= OnDragStart;
            rotateClickAction.performed -= OnRotateStart;

            controls.Disable();
        }

        void Start()
        {
            newPosition = transform.position;
            newRotation = transform.rotation;
            newZoom = cameraTransform.localPosition;
        }

        void Update()
        {
            cursorPos = cursorAction.ReadValue<Vector2>();

            bool isFollowing = HandleFollow();

            if (!isFollowing)
            {
                HandleMovementInput();
                HandleDrag();
            }

            CheckDrag();
            HandleMouseRotation();
            HandleAxisRotation();
            HandleZoom();

            ApplyCameraTransform();
        }

        void CheckDrag()
        {
            if (dragClickAction.IsPressed())
            {
                dragHoldTime += Time.deltaTime;

                if (dragHoldTime >= dragThreshold)
                    isDragging = true;
            }
            else
            {
                dragHoldTime = 0f;
                isDragging = false;
            }
        }

        bool RemoveFollow()
        {
            followTransform = null;

                newPosition = transform.position;
                newRotation = transform.rotation;

                return false;
        }

        // FOLLOW TARGET
        bool HandleFollow()
        {
            if (followTransform == null)
                return false;

            // Detect drag input
            if (isDragging)
                return RemoveFollow();
        
            // Detect WASD input
            Vector2 moveInput = moveAction.ReadValue<Vector2>();

            if (moveInput.sqrMagnitude > 0.1f)
                return RemoveFollow();

            newPosition = followTransform.position;

            // Still allow escape to cancel follow
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                followTransform = null;

                newPosition = transform.position;
                newRotation = transform.rotation;

                return false;
            }

            return true;
        }

        public void SetFollowTransform(Transform transform)
        {
            followTransform = transform;
        }

        // DRAG START
        void OnDragStart(InputAction.CallbackContext ctx)
        {
            Plane plane = new(Vector3.up, Vector3.zero);
            Ray ray = cam.ScreenPointToRay(cursorPos);

            if (plane.Raycast(ray, out float entry))
            {
                dragStartPosition = ray.GetPoint(entry);
            }
        }

        // DRAG UPDATE
        void HandleDrag()
        {
            if (!dragClickAction.IsPressed())
                return;

            Plane plane = new Plane(Vector3.up, Vector3.zero);
            Ray ray = cam.ScreenPointToRay(cursorPos);

            if (plane.Raycast(ray, out float entry))
            {
                dragCurrentPosition = ray.GetPoint(entry);

                newPosition = transform.position +
                              dragStartPosition -
                              dragCurrentPosition;
            }
        }

        // MOUSE ROTATION
        void OnRotateStart(InputAction.CallbackContext ctx)
        {
            isRotating = true;
            rotateStartPosition = cursorPos;
        }

        void HandleMouseRotation()
        {
            if (!isRotating)
                return;

            rotateCurrentPosition = cursorPos;

            Vector2 difference = rotateStartPosition - rotateCurrentPosition;
            rotateStartPosition = rotateCurrentPosition;

            newRotation *= Quaternion.Euler(
                Vector3.up * (-difference.x / 5f)
            );
        }

        // AXIS ROTATION (Q/E or stick)
        void HandleAxisRotation()
        {
            float input = rotateAxisAction.ReadValue<float>();

            if (Mathf.Abs(input) < 0.01f)
                return;

            newRotation *= Quaternion.Euler(
                Vector3.up * (-input * rotationAmount * Time.deltaTime)
            );
        }

        // MOVEMENT
        void HandleMovementInput()
        {
            Vector2 input = moveAction.ReadValue<Vector2>();

            float zoomDistance = cameraTransform.localPosition.magnitude;

            float scaledSpeed =
                normalSpeed *
                Mathf.Log(zoomDistance + 1) *
                movementScale;

            movementSpeed = scaledSpeed;

            Vector3 movement =
                transform.forward * input.y +
                transform.right * input.x;

            if (movement != Vector3.zero)
            {
                movement.Normalize();

                newPosition += movement *
                               movementSpeed *
                               Time.deltaTime;
            }
        }

        // ZOOM
        void HandleZoom()
        {
            float scroll = -zoomAction.ReadValue<float>();

            if (scroll == 0)
                return;

            float distance = newZoom.magnitude;

            float zoomAmount =
                Mathf.Log(distance + 1) *
                zoomSensitivity;

            newZoom += cameraTransform.localPosition.normalized *
                       scroll *
                       zoomAmount;

            distance = Mathf.Clamp(
                newZoom.magnitude,
                minZoom,
                maxZoom
            );

            newZoom = newZoom.normalized * distance;
        }

        // APPLY
        void ApplyCameraTransform()
        {
            transform.position = Vector3.Lerp(
                transform.position,
                newPosition,
                Time.deltaTime * movementTime
            );

            transform.rotation = Quaternion.Lerp(
                transform.rotation,
                newRotation,
                Time.deltaTime * movementTime
            );

            cameraTransform.localPosition = Vector3.Lerp(
                cameraTransform.localPosition,
                newZoom,
                Time.deltaTime * movementTime
            );
        }
    }
}
