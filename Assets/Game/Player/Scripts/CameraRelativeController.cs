using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class CameraRelativeController : MonoBehaviour
{
    [Header("Input (New Input System)")]
    [Tooltip("Thumbstick / WASD Vector2 action (e.g., Player/Move).")]
    public InputActionProperty moveAction;
    [Tooltip("Jump button action (e.g., Player/Jump).")]
    public InputActionProperty jumpAction;
    [Tooltip("Generic button #1 action (fires OnButtonOne).")]
    public InputActionProperty buttonOneAction;
    [Tooltip("Generic button #2 action (fires OnButtonTwo).")]
    public InputActionProperty buttonTwoAction;

    [Header("Button Events")]
    public UnityEvent OnButtonOne;
    public UnityEvent OnButtonTwo;

    [Header("Movement")]
    [Tooltip("Units per second at full stick deflection.")]
    public float moveSpeed = 4.0f;
    [Tooltip("How quickly velocity reaches target when starting/stopping.")]
    public float acceleration = 12f;
    [Tooltip("How quickly velocity decays when no input is given.")]
    public float deceleration = 16f;
    [Tooltip("Degrees per second for character rotation toward move direction.")]
    public float rotationSpeed = 540f;

    [Header("Jump & Gravity")]
    [Tooltip("Height in meters.")]
    public float jumpHeight = 1.4f;
    [Tooltip("Gravity (negative). Unity default ~ -9.81.")]
    public float gravity = -15f;
    [Tooltip("Small downward force to keep grounded on slopes.")]
    public float stickToGroundForce = -2f;

    [Header("Camera")]
    [Tooltip("Camera that determines forward/right. Defaults to Camera.main if null.")]
    public Transform cameraTransform;

    [Header("Animator (optional)")]
    [Tooltip("Optional Animator. Safe if left null for capsule tests.")]
    public Animator animator;
    [Tooltip("Animator float param for speed (Y).")]
    public string speedParamY = "Y";
    [Tooltip("Animator float param for turn (X).")]
    public string turnParamX = "X";
    [Tooltip("Maximum absolute value applied to X while turning.")]
    public float turnXMax = 1f;
    [Tooltip("Angle (deg) above which we consider 'actively turning' and push X.")]
    public float turnAngleThreshold = 5f;
    [Tooltip("How fast Animator X blends toward target.")]
    public float animXLerpSpeed = 8f;
    [Tooltip("How fast Animator Y blends toward target.")]
    public float animYLerpSpeed = 10f;

    CharacterController _cc;
    Transform _cam;
    Vector3 _planarVelocity;   // xz
    float _verticalVelocity;   // y
    float _animX;              // cached animator X
    float _animY;              // cached animator Y

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _cam = cameraTransform != null ? cameraTransform : (Camera.main ? Camera.main.transform : null);
    }

    void OnEnable()
    {
        EnableAction(moveAction);
        EnableAction(jumpAction);
        EnableAction(buttonOneAction);
        EnableAction(buttonTwoAction);

        if (buttonOneAction.action != null)
            buttonOneAction.action.performed += OnButtonOnePerformed;
        if (buttonTwoAction.action != null)
            buttonTwoAction.action.performed += OnButtonTwoPerformed;

        if (jumpAction.action != null)
            jumpAction.action.performed += OnJumpPerformed;
    }

    void OnDisable()
    {
        if (buttonOneAction.action != null)
            buttonOneAction.action.performed -= OnButtonOnePerformed;
        if (buttonTwoAction.action != null)
            buttonTwoAction.action.performed -= OnButtonTwoPerformed;

        if (jumpAction.action != null)
            jumpAction.action.performed -= OnJumpPerformed;

        DisableAction(moveAction);
        DisableAction(jumpAction);
        DisableAction(buttonOneAction);
        DisableAction(buttonTwoAction);
    }

    void Update()
    {
        // --- INPUT ---
        Vector2 moveInput = ReadVector2(moveAction);
        Vector3 desiredPlanar = Vector3.zero;

        // Camera-relative basis (falls back to world axes if no camera found)
        Vector3 camForward = Vector3.forward;
        Vector3 camRight = Vector3.right;
        if (_cam != null)
        {
            camForward = _cam.forward; camForward.y = 0f; camForward.Normalize();
            camRight = _cam.right;     camRight.y = 0f;   camRight.Normalize();
        }
        desiredPlanar = camForward * moveInput.y + camRight * moveInput.x;
        float inputMag = Mathf.Clamp01(desiredPlanar.magnitude);
        if (inputMag > 0f) desiredPlanar.Normalize();
        desiredPlanar *= moveSpeed * inputMag;

        // --- ACCEL/DECEL ---
        float lerpRate = (inputMag > 0f) ? acceleration : deceleration;
        _planarVelocity = Vector3.MoveTowards(_planarVelocity, desiredPlanar, lerpRate * Time.deltaTime);

        // --- ROTATION (walk-turn toward motion) ---
        Vector3 facingDir = _planarVelocity.sqrMagnitude > 0.0001f ? _planarVelocity : desiredPlanar;
        if (facingDir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(facingDir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        // --- GRAVITY / JUMP ---
        if (_cc.isGrounded)
        {
            if (_verticalVelocity < 0f)
                _verticalVelocity = stickToGroundForce; // a slight push to keep grounded
        }
        _verticalVelocity += gravity * Time.deltaTime;

        // --- MOVE ---
        Vector3 velocity = _planarVelocity;
        velocity.y = _verticalVelocity;
        _cc.Move(velocity * Time.deltaTime);

        // If we walked off a step and landed this frame, reset tiny downward speed
        if (_cc.isGrounded && _verticalVelocity < 0 && Mathf.Abs(_verticalVelocity - stickToGroundForce) > 0.01f)
            _verticalVelocity = stickToGroundForce;

        // --- ANIMATOR (optional) ---
        if (animator != null)
        {
            // Y = speed (planar magnitude)
            float targetY = new Vector2(_planarVelocity.x, _planarVelocity.z).magnitude;
            _animY = Mathf.Lerp(_animY, targetY, 1f - Mathf.Exp(-animYLerpSpeed * Time.deltaTime));
            animator.SetFloat(speedParamY, _animY);

            // X = turning direction hint while rotating toward the desired motion
            float targetX = 0f;
            if (inputMag > 0.01f)
            {
                Vector3 toLook = (camForward * moveInput.y + camRight * moveInput.x);
                if (toLook.sqrMagnitude > 0.0001f)
                {
                    toLook.y = 0f; toLook.Normalize();
                    float angle = Vector3.SignedAngle(transform.forward, toLook, Vector3.up);
                    float absAngle = Mathf.Abs(angle);
                    if (absAngle > turnAngleThreshold)
                    {
                        // Push to +/- turnXMax while rotating; scale slightly by angle but clamp to [-turnXMax, turnXMax]
                        targetX = Mathf.Clamp(angle / 90f, -1f, 1f) * turnXMax;
                    }
                }
            }
            _animX = Mathf.Lerp(_animX, targetX, 1f - Mathf.Exp(-animXLerpSpeed * Time.deltaTime));
            animator.SetFloat(turnParamX, _animX);
        }
    }

    // --- Public helpers you can wire to other events if needed ---
    public void ForceJump()
    {
        TryJump();
    }

    // --- Internals ---
    void OnJumpPerformed(InputAction.CallbackContext ctx)
    {
        TryJump();
    }

    void TryJump()
    {
        if (!_cc.isGrounded) return;
        if (jumpHeight <= 0f || gravity >= 0f) return; // sanity check
        _verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
    }

    void OnButtonOnePerformed(InputAction.CallbackContext ctx)
    {
        OnButtonOne?.Invoke();
    }

    void OnButtonTwoPerformed(InputAction.CallbackContext ctx)
    {
        OnButtonTwo?.Invoke();
    }

    static void EnableAction(InputActionProperty prop)
    {
        if (prop.action != null && !prop.action.enabled) prop.action.Enable();
    }

    static void DisableAction(InputActionProperty prop)
    {
        if (prop.action != null && prop.action.enabled) prop.action.Disable();
    }

    static Vector2 ReadVector2(InputActionProperty prop)
    {
        return prop.action != null ? prop.action.ReadValue<Vector2>() : Vector2.zero;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!_cc) _cc = GetComponent<CharacterController>();
        if (!cameraTransform)
        {
            var cam = Camera.main;
            if (cam) _cam = cam.transform;
        }
    }
#endif
}
