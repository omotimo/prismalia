// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Prismalia.Traversal
{
    public enum LocomotionState
    {
        Grounded = 0,
        Airborne = 1,
        WallClimbing = 2,
        Gliding = 3,
        DiveBoosting = 4,
        PlungeAttacking = 5
    }

    /// <summary>
    /// CharacterController-driven 3D aerial traversal state machine:
    /// Sprint, Wall-Climb, Wall-Kick, Prism-Wing Gliding, Updraft Soaring, and Plunge Strike.
    /// Zero per-frame heap allocations.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class AerialTravelerController : MonoBehaviour
    {
        [Header("Ground & Air Tuning")]
        [SerializeField] private float groundMoveSpeed = 9.5f;
        [SerializeField] private float sprintMultiplier = 1.45f;
        [SerializeField] private float jumpHeight = 3.2f;
        [SerializeField] private float gravity = -24.0f;

        [Header("Glider & Updraft Tuning")]
        [SerializeField] private float glideForwardSpeed = 16.5f;
        [SerializeField] private float diveBoostForwardSpeed = 25.0f;
        [SerializeField] private float glideSinkSpeed = -2.35f;
        [SerializeField] private float diveSinkSpeed = -18.0f;
        [SerializeField] private float plungeSpeed = -38.0f;

        [Header("Wall Climb & Stamina")]
        [SerializeField] private float climbSpeed = 6.2f;
        [SerializeField] private float climbDetectDistance = 1.15f;
        [SerializeField] private float maxStamina = 100.0f;
        [SerializeField] private LayerMask climbableMask = ~0;

        [Header("Visual Rig References")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform leftGliderWing;
        [SerializeField] private Transform rightGliderWing;
        [SerializeField] private Transform cameraReference;

        private CharacterController _controller;
        private Vector3 _velocity;
        private Vector3 _lastSafeGroundPosition = new Vector3(-39.0f, 11.0f, -29.0f);
        private float _wingDeployProgress;
        private float _landingSquashTimer;
        private float _idlePhase;

        private const float MaxTerminalFallSpeed = -45.0f;
        private const float VoidRescueY = -8.0f;

        // Programmatic override hooks for automated PlayMode verification & bot testing
        private Vector2 _simulatedMoveInput;
        private bool _hasSimulatedInput;
        private bool _pendingJumpOrGlide;
        private bool _pendingPlunge;

        public LocomotionState State { get; private set; } = LocomotionState.Grounded;
        public float CurrentStamina { get; private set; } = 100.0f;
        public float MaxStamina => maxStamina;
        public bool IsInUpdraft { get; private set; }
        public Vector3 Velocity => _velocity;

        public event Action<Vector3> PlungeImpactOccurred;

        public void BindVisualRig(Transform visual, Transform leftWing, Transform rightWing, Transform camTransform)
        {
            visualRoot = visual;
            leftGliderWing = leftWing;
            rightGliderWing = rightWing;
            cameraReference = camTransform;
        }

        public void SetSimulatedMoveInput(Vector2 move)
        {
            _simulatedMoveInput = Vector2.ClampMagnitude(move, 1.0f);
            _hasSimulatedInput = move.sqrMagnitude > 0.0001f;
        }

        public void ClearSimulatedInput()
        {
            _simulatedMoveInput = Vector2.zero;
            _hasSimulatedInput = false;
        }

        public void TriggerJumpOrGlideToggle() => _pendingJumpOrGlide = true;
        public void TriggerPlungeStrike() => _pendingPlunge = true;

        public void TeleportTo(Vector3 worldPosition)
        {
            if (_controller == null) _controller = GetComponent<CharacterController>();
            _controller.enabled = false;
            transform.position = worldPosition;
            _velocity = Vector3.zero;
            State = LocomotionState.Airborne;
            _controller.enabled = true;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            CurrentStamina = maxStamina;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            ReadInput(out Vector2 moveInput, out bool sprinting, out bool jumpPressed, out bool diveHeld, out bool plungePressed);

            bool groundedNow = _controller.isGrounded;
            IsInUpdraft = UpdraftZone.TrySampleUpdraft(transform.position, out float updraftAccel, out float updraftMaxSpeed);

            // Auto-deploy glider wings when entering a strong updraft mid-air
            if (!groundedNow && IsInUpdraft && State == LocomotionState.Airborne)
            {
                State = LocomotionState.Gliding;
            }

            if (groundedNow && transform.position.y > -2.0f)
            {
                _lastSafeGroundPosition = transform.position;
            }

            UpdateStateMachine(dt, groundedNow, moveInput, sprinting, jumpPressed, diveHeld, plungePressed, updraftAccel, updraftMaxSpeed);

            Vector3 step = _velocity * dt;
            bool clampedPlungeLanding = false;

            // Prevent high-speed plunge attacks from tunneling through floor colliders
            if (State == LocomotionState.PlungeAttacking && step.y < -0.5f)
            {
                Vector3 castOrigin = transform.position + Vector3.up * 0.5f;
                float castDist = (-step.y) + 0.65f;
                if (Physics.SphereCast(castOrigin, _controller.radius * 0.85f, Vector3.down, out RaycastHit hit, castDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform != transform && !hit.transform.IsChildOf(transform))
                    {
                        float maxDrop = Mathf.Max(0.0f, hit.distance - 0.5f);
                        step.y = -maxDrop;
                        clampedPlungeLanding = true;
                    }
                }
            }

            CollisionFlags moveFlags = _controller.Move(step);

            if ((clampedPlungeLanding || (moveFlags & CollisionFlags.Below) != 0) && State == LocomotionState.PlungeAttacking)
            {
                PlungeImpactOccurred?.Invoke(transform.position);
                _landingSquashTimer = 0.14f;
                _velocity.y = -2.5f;
                State = LocomotionState.Grounded;
            }

            // Automatic void-fall rescue so the player can never get stuck below the world
            if (transform.position.y < VoidRescueY)
            {
                TeleportTo(_lastSafeGroundPosition + Vector3.up * 2.5f);
                State = LocomotionState.Gliding;
            }

            UpdateVisualLifeAndWings(dt, moveInput);
        }

        private void ReadInput(out Vector2 move, out bool sprint, out bool jumpPressed, out bool diveHeld, out bool plungePressed)
        {
            move = _hasSimulatedInput ? _simulatedMoveInput : Vector2.zero;
            sprint = false;
            jumpPressed = _pendingJumpOrGlide;
            diveHeld = false;
            plungePressed = _pendingPlunge;

            _pendingJumpOrGlide = false;
            _pendingPlunge = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (!_hasSimulatedInput)
                {
                    float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                            - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                    float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                            - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                    move = Vector2.ClampMagnitude(new Vector2(x, y), 1.0f);
                }

                sprint = kb.leftShiftKey.isPressed;
                if (kb.spaceKey.wasPressedThisFrame) jumpPressed = true;
                diveHeld = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
                if (kb.fKey.wasPressedThisFrame) plungePressed = true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && State != LocomotionState.Grounded)
            {
                plungePressed = true;
            }
        }

        private Vector3 ComputeWorldMoveDirection(Vector2 moveInput)
        {
            if (moveInput.sqrMagnitude < 0.001f) return Vector3.zero;

            Transform cam = cameraReference != null ? cameraReference : (Camera.main != null ? Camera.main.transform : null);
            if (cam == null)
            {
                return new Vector3(moveInput.x, 0f, moveInput.y).normalized;
            }

            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 right = cam.right;
            right.y = 0f;
            right.Normalize();

            return (fwd * moveInput.y + right * moveInput.x).normalized;
        }

        private bool CheckClimbableWallAhead(Vector3 desiredDir, out RaycastHit wallHit)
        {
            Vector3 probeDir = desiredDir.sqrMagnitude > 0.01f ? desiredDir : transform.forward;
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            if (Physics.Raycast(origin, probeDir, out wallHit, climbDetectDistance, climbableMask, QueryTriggerInteraction.Ignore))
            {
                return Mathf.Abs(wallHit.normal.y) < 0.38f;
            }
            return false;
        }

        private void UpdateStateMachine(
            float dt,
            bool groundedNow,
            Vector2 moveInput,
            bool sprinting,
            bool jumpPressed,
            bool diveHeld,
            bool plungePressed,
            float updraftAccel,
            float updraftMaxSpeed)
        {
            Vector3 worldDir = ComputeWorldMoveDirection(moveInput);

            if (groundedNow && _velocity.y <= 0.1f)
            {
                if (State == LocomotionState.PlungeAttacking)
                {
                    PlungeImpactOccurred?.Invoke(transform.position);
                    _landingSquashTimer = 0.14f;
                }
                else if (State != LocomotionState.Grounded)
                {
                    _landingSquashTimer = 0.10f;
                }

                State = LocomotionState.Grounded;
                CurrentStamina = Mathf.Min(maxStamina, CurrentStamina + 42.0f * dt);

                float speed = groundMoveSpeed * (sprinting ? sprintMultiplier : 1.0f);
                _velocity.x = worldDir.x * speed;
                _velocity.z = worldDir.z * speed;
                _velocity.y = -2.5f;

                if (worldDir.sqrMagnitude > 0.01f)
                {
                    RotateToward(worldDir, 14.0f, dt);
                }

                if (jumpPressed)
                {
                    _velocity.y = Mathf.Sqrt(jumpHeight * -2.0f * gravity);
                    State = IsInUpdraft ? LocomotionState.Gliding : LocomotionState.Airborne;
                }
                else if (moveInput.y > 0.5f && CurrentStamina > 10.0f && CheckClimbableWallAhead(worldDir, out RaycastHit hit))
                {
                    State = LocomotionState.WallClimbing;
                    RotateToward(-hit.normal, 25.0f, dt);
                }
                return;
            }

            // Wall Climbing state
            if (State == LocomotionState.WallClimbing)
            {
                if (CurrentStamina <= 0f || !CheckClimbableWallAhead(transform.forward, out RaycastHit wallHit))
                {
                    State = LocomotionState.Airborne;
                    _velocity = transform.forward * 3.5f + Vector3.up * 4.5f;
                    return;
                }

                CurrentStamina = Mathf.Max(0f, CurrentStamina - 14.0f * dt);
                RotateToward(-wallHit.normal, 20.0f, dt);

                if (jumpPressed)
                {
                    // Wall-kick launch into Glide
                    Vector3 kickDir = (wallHit.normal + Vector3.up * 1.15f).normalized;
                    _velocity = kickDir * 13.5f;
                    State = LocomotionState.Gliding;
                    return;
                }

                Vector3 rightOnWall = Vector3.Cross(Vector3.up, -wallHit.normal).normalized;
                _velocity = Vector3.up * (moveInput.y * climbSpeed) + rightOnWall * (moveInput.x * climbSpeed * 0.75f) - wallHit.normal * 1.5f;
                return;
            }

            // Trigger Plunge Strike from any aerial state
            if (plungePressed && State != LocomotionState.PlungeAttacking)
            {
                State = LocomotionState.PlungeAttacking;
                _velocity.x *= 0.35f;
                _velocity.z *= 0.35f;
                _velocity.y = plungeSpeed;
                return;
            }

            if (State == LocomotionState.PlungeAttacking)
            {
                // Allow canceling a plunge straight back into gliding with Space
                if (jumpPressed)
                {
                    State = LocomotionState.Gliding;
                    _velocity.y = glideSinkSpeed;
                    return;
                }
                _velocity.y = Mathf.Max(_velocity.y + gravity * dt, MaxTerminalFallSpeed);
                return;
            }

            // Toggle Gliding mid-air
            if (jumpPressed)
            {
                State = (State == LocomotionState.Gliding || State == LocomotionState.DiveBoosting)
                    ? LocomotionState.Airborne
                    : LocomotionState.Gliding;
            }

            // Engage wall climb mid-air when pressing into a cliff face
            if (State == LocomotionState.Airborne && moveInput.y > 0.4f && CurrentStamina > 8.0f && CheckClimbableWallAhead(worldDir, out _))
            {
                State = LocomotionState.WallClimbing;
                return;
            }

            if (State == LocomotionState.Gliding || State == LocomotionState.DiveBoosting)
            {
                State = diveHeld ? LocomotionState.DiveBoosting : LocomotionState.Gliding;
                CurrentStamina = Mathf.Max(0f, CurrentStamina - (IsInUpdraft ? 0f : 3.5f * dt));
                if (CurrentStamina <= 0f && !IsInUpdraft)
                {
                    State = LocomotionState.Airborne;
                }
                else
                {
                    Vector3 steerDir = worldDir.sqrMagnitude > 0.01f ? worldDir : transform.forward;
                    RotateToward(steerDir, 6.5f, dt);

                    float targetHorizSpeed = State == LocomotionState.DiveBoosting ? diveBoostForwardSpeed : glideForwardSpeed;
                    Vector3 targetHoriz = transform.forward * targetHorizSpeed;
                    _velocity.x = Mathf.Lerp(_velocity.x, targetHoriz.x, 5.5f * dt);
                    _velocity.z = Mathf.Lerp(_velocity.z, targetHoriz.z, 5.5f * dt);

                    if (IsInUpdraft && State != LocomotionState.DiveBoosting)
                    {
                        _velocity.y = Mathf.MoveTowards(_velocity.y, updraftMaxSpeed, updraftAccel * dt);
                    }
                    else
                    {
                        float targetSink = State == LocomotionState.DiveBoosting ? diveSinkSpeed : glideSinkSpeed;
                        _velocity.y = Mathf.Lerp(_velocity.y, targetSink, 7.0f * dt);
                    }
                    return;
                }
            }

            // Standard Airborne physics
            State = LocomotionState.Airborne;
            Vector3 airHoriz = worldDir * groundMoveSpeed;
            _velocity.x = Mathf.Lerp(_velocity.x, airHoriz.x, 4.0f * dt);
            _velocity.z = Mathf.Lerp(_velocity.z, airHoriz.z, 4.0f * dt);
            _velocity.y = Mathf.Max(_velocity.y + gravity * dt, MaxTerminalFallSpeed);
            if (worldDir.sqrMagnitude > 0.01f)
            {
                RotateToward(worldDir, 8.0f, dt);
            }
        }

        private void RotateToward(Vector3 dir, float turnSpeed, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(turnSpeed * dt));
        }

        private void UpdateVisualLifeAndWings(float dt, Vector2 moveInput)
        {
            bool wingsActive = State == LocomotionState.Gliding || State == LocomotionState.DiveBoosting;
            float targetWing = wingsActive ? (State == LocomotionState.DiveBoosting ? 0.62f : 1.0f) : 0.0f;
            _wingDeployProgress = Mathf.MoveTowards(_wingDeployProgress, targetWing, 7.5f * dt);

            if (leftGliderWing != null && rightGliderWing != null)
            {
                bool showWings = _wingDeployProgress > 0.01f;
                if (leftGliderWing.gameObject.activeSelf != showWings) leftGliderWing.gameObject.SetActive(showWings);
                if (rightGliderWing.gameObject.activeSelf != showWings) rightGliderWing.gameObject.SetActive(showWings);

                if (showWings)
                {
                    float s = _wingDeployProgress;
                    float bank = -moveInput.x * 16.0f;
                    float flutter = Mathf.Sin(Time.time * (IsInUpdraft ? 14.0f : 7.0f)) * 3.5f;
                    leftGliderWing.localScale = new Vector3(-1.65f * s, 1.0f * s, 0.95f * s);
                    rightGliderWing.localScale = new Vector3(1.65f * s, 1.0f * s, 0.95f * s);
                    leftGliderWing.localRotation = Quaternion.Euler(8f, -14f, 12f + flutter + bank);
                    rightGliderWing.localRotation = Quaternion.Euler(8f, 14f, -12f - flutter + bank);
                }
            }

            if (visualRoot != null)
            {
                _idlePhase += dt * 3.6f;
                float bob = State == LocomotionState.Grounded && moveInput.sqrMagnitude < 0.02f
                    ? Mathf.Sin(_idlePhase) * 0.025f
                    : 0f;

                float squashY = 1.0f;
                float squashXZ = 1.0f;
                if (_landingSquashTimer > 0f)
                {
                    _landingSquashTimer = Mathf.Max(0f, _landingSquashTimer - dt);
                    squashY = 0.84f;
                    squashXZ = 1.10f;
                }

                visualRoot.localPosition = new Vector3(0f, bob, 0f);
                visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, new Vector3(squashXZ, squashY, squashXZ), 18f * dt);
            }
        }
    }
}
