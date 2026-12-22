using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED
using UnityEngine.InputSystem;
#endif

namespace i5.VirtualAgents.Examples
{
    /// <summary>
    /// Simple Play-mode orbit, pan, and zoom camera controller with Overview and Follow Agent presets.
    /// </summary>
    public class SampleCameraController : MonoBehaviour
    {
        [SerializeField] private FrameworkPlaygroundController controller;

        [Header("Camera Controls")]
        [SerializeField] private float defaultDistance = 7.5f;
        [SerializeField] private float minDistance = 2.5f;
        [SerializeField] private float maxDistance = 18f;
        [SerializeField] private float orbitSpeed = 0.22f;
        [SerializeField] private float zoomSpeed = 0.1f;
        [SerializeField] private float panSpeed = 6f;
        [SerializeField] private float smoothSpeed = 10f;
        [SerializeField] private Vector3 followOffset = new Vector3(0f, 1.2f, 0f);

        private Vector3 overviewPivot;
        private float overviewYaw;
        private float overviewPitch;
        private float overviewDistance;

        private Vector3 pivot;
        private float yaw;
        private float pitch;
        private float distance;
        private bool isFollowingAgent;
        private bool isOrbiting;
#if !(ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED) && ENABLE_LEGACY_INPUT_MANAGER
        private Vector2 lastMousePosition;
#endif

        public bool IsFollowingAgent => isFollowingAgent;
        public bool IsOrbiting => isOrbiting;

        private void Start()
        {
            Vector3 angles = transform.eulerAngles;
            overviewYaw = angles.y;
            overviewPitch = angles.x;
            overviewDistance = defaultDistance;
            overviewPivot = transform.position + transform.forward * overviewDistance;

            pivot = overviewPivot;
            yaw = overviewYaw;
            pitch = overviewPitch;
            distance = overviewDistance;
        }

        private void LateUpdate()
        {
            HandlePointerOrbitAndZoom();
            HandleKeyboardPan();

            if (isFollowingAgent)
            {
                Vector3 targetPivot = controller.ActiveAgent.transform.position + followOffset;
                pivot = Vector3.Lerp(pivot, targetPivot, Time.deltaTime * smoothSpeed);
            }

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desiredPosition = pivot - rotation * Vector3.forward * distance;

            transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.deltaTime * smoothSpeed);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, Time.deltaTime * smoothSpeed);
        }

        public void FocusOverview()
        {
            isFollowingAgent = false;
            pivot = overviewPivot;
            yaw = overviewYaw;
            pitch = overviewPitch;
            distance = overviewDistance;
        }

        public void ToggleFollowAgent()
        {
            isFollowingAgent = !isFollowingAgent;
            if (!isFollowingAgent)
            {
                FocusOverview();
            }
            else
            {
                distance = Mathf.Clamp(distance, minDistance, 6.5f);
            }
        }

        private void HandlePointerOrbitAndZoom()
        {
#if ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            bool isPointerOverUI = EventSystem.current.IsPointerOverGameObject();
            bool orbitButtonPressed = mouse.rightButton.isPressed || mouse.middleButton.isPressed;

            if (!isPointerOverUI && (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
            {
                isOrbiting = true;
            }

            if (!orbitButtonPressed)
            {
                isOrbiting = false;
            }

            if (isOrbiting)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * orbitSpeed;
                pitch = Mathf.Clamp(pitch - delta.y * orbitSpeed, 10f, 80f);
            }

            if (!isPointerOverUI)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);
                }
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool isPointerOverUI = EventSystem.current.IsPointerOverGameObject();
            bool orbitButtonPressed = Input.GetMouseButton(1) || Input.GetMouseButton(2);

            if (!isPointerOverUI && (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)))
            {
                isOrbiting = true;
                lastMousePosition = Input.mousePosition;
            }

            if (!orbitButtonPressed)
            {
                isOrbiting = false;
            }

            if (isOrbiting)
            {
                Vector2 currentMousePosition = Input.mousePosition;
                Vector2 delta = currentMousePosition - lastMousePosition;
                lastMousePosition = currentMousePosition;
                yaw += delta.x * orbitSpeed;
                pitch = Mathf.Clamp(pitch - delta.y * orbitSpeed, 10f, 80f);
            }

            if (!isPointerOverUI)
            {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - scroll * zoomSpeed * 10f, minDistance, maxDistance);
                }
            }
#endif
        }

        private void HandleKeyboardPan()
        {
            Vector2 move = Vector2.zero;

#if ENABLE_INPUT_SYSTEM && INPUT_SYSTEM_INSTALLED
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
#endif

            if (move.sqrMagnitude < 0.01f)
            {
                return;
            }

            isFollowingAgent = false;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            pivot += (forward * move.y + right * move.x).normalized * (panSpeed * Time.deltaTime);
        }
    }
}
