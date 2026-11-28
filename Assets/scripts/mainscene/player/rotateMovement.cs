using UnityEngine;
using UnityEngine.EventSystems;

namespace Player
{
    public class rotateMovement : MonoBehaviour
    {
        public const float MaxRawAxisSpike = 35f;
        public const float MaxDegreesPerFrame = 20f;
        private const float ReferenceFrameTime = 1f / 60f;

        [SerializeField] private float _rotateSpeed = 75f;
        [SerializeField] private float _normalFov = 60f;
        [SerializeField] private float _zoomFov = 24f;
        [SerializeField] private float _zoomSpeed = 10f;
        [SerializeField] private float _heightSpeed = 0.65f;
        [SerializeField] private float _minHeight = 1.50f;
        [SerializeField] private float _maxHeight = 2.85f;

        private Camera _playerCamera;
        private Vector2 _rotation;
        private bool _wasCursorLocked;
        private int _skipMouseFrames;

        public static bool IsCameraLocked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>
        /// Filters and clamps raw mouse axis deltas to reject Chromium pointer-lock warp spikes
        /// and keep sensitivity frame-rate independent.
        /// </summary>
        public static Vector2 FilterMouseDelta(Vector2 rawDelta, float rotateSpeed, float zoomScale)
        {
            if (float.IsNaN(rawDelta.x) || float.IsNaN(rawDelta.y) ||
                float.IsInfinity(rawDelta.x) || float.IsInfinity(rawDelta.y))
                return Vector2.zero;

            if (Mathf.Abs(rawDelta.x) > MaxRawAxisSpike || Mathf.Abs(rawDelta.y) > MaxRawAxisSpike)
                return Vector2.zero;

            float scale = rotateSpeed * zoomScale * ReferenceFrameTime;
            float dx = Mathf.Clamp(rawDelta.x * scale, -MaxDegreesPerFrame, MaxDegreesPerFrame);
            float dy = Mathf.Clamp(rawDelta.y * scale, -MaxDegreesPerFrame, MaxDegreesPerFrame);
            return new Vector2(dx, dy);
        }

        private void Awake()
        {
            ApplySettings();
        }

        private void OnEnable()
        {
            GameSettings.OnChanged += ApplySettings;
        }

        private void OnDisable()
        {
            GameSettings.OnChanged -= ApplySettings;
        }

        public void ApplySettings()
        {
            _normalFov = GameSettings.Fov;
            _rotateSpeed = GameSettings.Sensitivity;
            _zoomFov = GameSettings.ZoomFov;
            if (_playerCamera != null && !Input.GetMouseButton(1))
            {
                _playerCamera.fieldOfView = _normalFov;
            }
        }

        private void Start()
        {
            _playerCamera = GetComponentInChildren<Camera>();
            if (_playerCamera != null)
            {
                Vector3 euler = _playerCamera.transform.localEulerAngles;
                float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                float yaw = Mathf.Repeat(euler.y + 180f, 360f) - 180f;
                _rotation = new Vector2(Mathf.Clamp(pitch, -85f, 85f), yaw);
                _playerCamera.fieldOfView = _normalFov;
            }

            // In WebGL, browsers reject Pointer Lock outside a user gesture; lock on first canvas click instead.
            if (Application.platform != RuntimePlatform.WebGLPlayer)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                _wasCursorLocked = true;
                _skipMouseFrames = 2;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                _wasCursorLocked = false;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                _skipMouseFrames = 2;
                _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;
            }
        }

        private void Update()
        {
            if (_playerCamera == null || ExitButton.IsPaused || HelpPanelController.IsOpen ||
                LabTutorialController.IsModalOpen || DevMenuController.IsOpen || SettingsPanelController.IsOpen)
            {
                _wasCursorLocked = false;
                return;
            }

            bool isLocked = Cursor.lockState == CursorLockMode.Locked;
            if (!isLocked)
            {
                _wasCursorLocked = false;
                HandleCameraAdjustments(false);

                if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    _skipMouseFrames = 2;
                }
                return;
            }

            if (!_wasCursorLocked)
            {
                _wasCursorLocked = true;
                _skipMouseFrames = 2;
            }

            bool zooming = Input.GetMouseButton(1);
            HandleCameraAdjustments(zooming);

            float targetFov = zooming ? _zoomFov : _normalFov;
            _playerCamera.fieldOfView = Mathf.Lerp(_playerCamera.fieldOfView, targetFov, Time.deltaTime * _zoomSpeed);

            if (RotaryKnob.IsAnyKnobDragging) return;

            if (_skipMouseFrames > 0)
            {
                _skipMouseFrames--;
                return;
            }

            float zoomScale = _normalFov > 0.01f ? _playerCamera.fieldOfView / _normalFov : 1f;
            Vector2 rawDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            Vector2 step = FilterMouseDelta(rawDelta, _rotateSpeed, zoomScale);

            _rotation.y = Mathf.Repeat(_rotation.y + step.x + 180f, 360f) - 180f;
            _rotation.x = Mathf.Clamp(_rotation.x - step.y, -85f, 85f);
            _playerCamera.transform.localRotation = Quaternion.Euler(_rotation.x, _rotation.y, 0f);
        }

        private void HandleCameraAdjustments(bool zooming)
        {
            bool plusDown = Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus);
            bool minusDown = Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus);
            bool plusHeld = Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.Plus) || Input.GetKey(KeyCode.KeypadPlus);
            bool minusHeld = Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus);
            bool ctrlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

            if (!ctrlHeld && (plusHeld || minusHeld || plusDown || minusDown))
            {
                float dir = (plusHeld || plusDown) ? 1f : -1f;
                float deltaY = dir * _heightSpeed * Time.deltaTime + ((plusDown || minusDown) ? dir * 0.04f : 0f);
                Vector3 pos = transform.position;
                pos.y = Mathf.Clamp(pos.y + deltaY, _minHeight, _maxHeight);
                transform.position = pos;
                LabSetupController.Instance?.ShowCameraStatus(
                    $"Высота камеры: {pos.y:0.00} м  ([+] / [−])");
            }

            if (zooming && LabSetupController.HoveredObject == null && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
            {
                _zoomFov = Mathf.Clamp(_zoomFov - Input.mouseScrollDelta.y * 2f, GameSettings.MinZoomFov, GameSettings.MaxZoomFov);
                GameSettings.ZoomFov = _zoomFov;
                LabSetupController.Instance?.ShowCameraStatus($"Зум лупы (FOV): {_zoomFov:0}°");
            }
        }
    }
}
