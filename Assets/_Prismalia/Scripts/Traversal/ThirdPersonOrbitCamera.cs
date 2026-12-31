// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;
using UnityEngine.InputSystem;

namespace Prismalia.Traversal
{
    /// <summary>
    /// Decoupled third-person mouse-orbit camera.
    /// Reads only the follow target's world position (never its rotation), so WASD movement
    /// and character facing never spin the player's camera view.
    /// Zero per-frame heap allocations.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonOrbitCamera : MonoBehaviour
    {
        [Header("Target & Offset")]
        [SerializeField] private Transform followTarget;
        [SerializeField] private AerialTravelerController traveler;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0.0f, 1.55f, 0.0f);

        [Header("Orbit Distance & Angles")]
        [SerializeField] private float defaultDistance = 6.2f;
        [SerializeField] private float minDistance = 3.5f;
        [SerializeField] private float maxDistance = 12.5f;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float minPitch = -22.0f;
        [SerializeField] private float maxPitch = 68.0f;

        [Header("Dynamic FOV")]
        [SerializeField] private float baseFov = 56.0f;
        [SerializeField] private float glideFov = 64.0f;
        [SerializeField] private float diveFov = 70.0f;

        [Header("Collision")]
        [SerializeField] private float collisionRadius = 0.28f;
        [SerializeField] private LayerMask collisionMask = ~0;

        private Camera _cam;
        private float _yaw = 44.0f;
        private float _pitch = 12.0f;
        private float _targetDistance = 6.2f;
        private float _currentDistance = 6.2f;
        private Vector3 _smoothedPivot;
        private bool _pivotInitialized;
        private float _trauma;
        private bool _gameplayInputActive;

        public float Yaw => _yaw;
        public float Pitch => _pitch;

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Clamp(value, 0.05f, 0.60f);
        }

        public void Configure(Transform target, AerialTravelerController controller, float initialYaw = 44.0f, float initialPitch = 12.0f)
        {
            followTarget = target;
            traveler = controller;
            _yaw = initialYaw;
            _pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
            _targetDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            _currentDistance = _targetDistance;

            if (followTarget != null)
            {
                _smoothedPivot = followTarget.position + pivotOffset;
                _pivotInitialized = true;
                Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0.0f);
                Vector3 pos = _smoothedPivot - (rot * Vector3.forward) * _currentDistance;
                transform.SetPositionAndRotation(pos, rot);
            }
        }

        public void SetGameplayInputActive(bool active)
        {
            _gameplayInputActive = active;
            if (Application.isBatchMode) return;

            if (active)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _targetDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            _currentDistance = _targetDistance;
        }

        private void LateUpdate()
        {
            if (followTarget == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0.0f) dt = 0.016f;

            // Update mouse orbit & cursor lock ONLY when in active gameplay
            if (_gameplayInputActive)
            {
                UpdateInput(dt);
            }

            // Follow target POSITION ONLY (never rotation) so WASD never rotates the camera
            Vector3 desiredPivot = followTarget.position + pivotOffset;
            if (!_pivotInitialized)
            {
                _smoothedPivot = desiredPivot;
                _pivotInitialized = true;
            }
            else
            {
                float pivotLerp = 1.0f - Mathf.Exp(-14.0f * dt);
                _smoothedPivot = Vector3.Lerp(_smoothedPivot, desiredPivot, pivotLerp);
            }

            Quaternion orbitRot = Quaternion.Euler(_pitch, _yaw, 0.0f);
            Vector3 backDir = -(orbitRot * Vector3.forward);

            // Prevent clipping through terrain/walls while ignoring hits on the player hierarchy
            float resolvedDist = _targetDistance;
            if (Physics.SphereCast(_smoothedPivot, collisionRadius, backDir, out RaycastHit hit, _targetDistance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != followTarget && !hit.transform.IsChildOf(followTarget))
                {
                    resolvedDist = Mathf.Clamp(hit.distance - 0.15f, 1.4f, _targetDistance);
                }
            }

            float distLerp = 1.0f - Mathf.Exp(-16.0f * dt);
            _currentDistance = Mathf.Lerp(_currentDistance, resolvedDist, distLerp);

            // Trauma-based camera shake offset (zero GC)
            Vector3 shakeOffset = Vector3.zero;
            if (_trauma > 0.001f)
            {
                float mag = _trauma * _trauma * 0.35f;
                float t = Time.unscaledTime * 28.0f;
                shakeOffset.x = (Mathf.PerlinNoise(t, 0.3f) * 2.0f - 1.0f) * mag;
                shakeOffset.y = (Mathf.PerlinNoise(0.7f, t) * 2.0f - 1.0f) * mag;
                _trauma = Mathf.Max(0.0f, _trauma - 1.45f * dt);
            }

            Vector3 camPos = _smoothedPivot + backDir * _currentDistance + orbitRot * shakeOffset;
            transform.SetPositionAndRotation(camPos, orbitRot);

            // Dynamic FOV response for Gliding and Dive Boost
            if (_cam != null)
            {
                float targetFov = baseFov;
                if (traveler != null)
                {
                    if (traveler.State == LocomotionState.DiveBoosting || traveler.State == LocomotionState.PlungeAttacking)
                    {
                        targetFov = diveFov;
                    }
                    else if (traveler.State == LocomotionState.Gliding)
                    {
                        targetFov = glideFov;
                    }
                }
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 1.0f - Mathf.Exp(-6.0f * dt));
            }
        }

        private void UpdateInput(float dt)
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (!Application.isBatchMode && kb != null)
            {
                bool altHeld = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                if (altHeld)
                {
                    if (Cursor.lockState != CursorLockMode.None)
                    {
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                    }
                }
                else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            if (mouse == null) return;

            bool allowOrbit = (Cursor.lockState == CursorLockMode.Locked) || mouse.rightButton.isPressed;
            if (allowOrbit)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, minPitch, maxPitch);
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                _targetDistance = Mathf.Clamp(_targetDistance - scrollY * 0.004f, minDistance, maxDistance);
            }
        }
    }
}
