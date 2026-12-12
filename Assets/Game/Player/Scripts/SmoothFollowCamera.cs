using UnityEngine;
using UnityEngine.InputSystem;

/// Two-transform third-person camera rig (zero roll):
/// - This script lives on the YawRig (parent).
/// - PitchArm is a child that rotates only on X.
/// - Camera is a child of PitchArm at local Z = -distance.
/// - YawRig follows the pivot (your "Camera Target") with smoothing.
/// - Spring-arm collision shortens distance and recovers smoothly.
/// Requires: a child "PitchArm" transform and your Camera under it.
public class ThirdPersonCameraRig : MonoBehaviour
{
    [Header("Rig Transforms")]
    [Tooltip("Usually your player's 'Camera Target' child (pivot).")]
    public Transform pivot;                 // follow point (on player)
    [Tooltip("Child under this object; rotates pitch only (X axis).")]
    public Transform pitchArm;              // child that rotates on X
    [Tooltip("Camera under the pitch arm. We'll place it at -distance.")]
    public Transform cam;                   // actual camera transform

    [Header("Follow")]
    [Tooltip("How quickly the YawRig position follows the pivot.")]
    public float followSmoothTime = 0.08f;

    [Header("Orbit (Input System)")]
    [Tooltip("Optional: right stick / mouse (Vector2).")]
    public InputActionProperty lookAction;
    public bool invertY = true;
    public float sensitivityYaw = 120f;     // deg/s
    public float sensitivityPitch = 80f;    // deg/s
    public Vector2 pitchLimits = new Vector2(-40f, 70f);
    [Tooltip("Ignore tiny stick / mouse noise.")]
    public float lookDeadzone = 0.1f;

    [Header("Framing")]
    [Tooltip("Vertical offset applied to the pitch arm (in local up).")]
    public float armHeight = 1.8f;
    [Tooltip("Default boom length (camera distance).")]
    public float distance = 4.0f;

    [Header("Collision / Spring Arm")]
    [Tooltip("Sphere radius for camera collision.")]
    public float collisionRadius = 0.25f;
    [Tooltip("Layers that can block the camera. EXCLUDE Player.")]
    public LayerMask obstacleMask = ~0;
    [Tooltip("Padding from obstacles when clipped.")]
    public float collisionPadding = 0.3f;
    [Tooltip("How quickly the boom returns to full length when clear.")]
    public float distanceReturnSpeed = 6f;

    [Header("Smoothing (Rotation)")]
    [Tooltip("Yaw smoothing seconds (parent yaw). Lower = snappier.")]
    public float yawSmooth = 0.05f;
    [Tooltip("Pitch smoothing seconds (child pitch). Lower = snappier.")]
    public float pitchSmooth = 0.05f;

    // Internals
    Vector3 _followVel;
    float _yaw, _pitch;
    float _currentDistance;
    float _yawVel;     // for SmoothDampAngle
    float _pitchVel;   // for SmoothDampAngle

    void OnEnable()
    {
        if (lookAction.action != null && !lookAction.action.enabled)
            lookAction.action.Enable();

        if (!pivot || !pitchArm || !cam)
        {
            Debug.LogWarning("[ThirdPersonCameraRig] Assign pivot, pitchArm, and cam.");
            enabled = false;
            return;
        }

        // Initialize rig state from current scene placement (roll-proof):
        // Parent yaw from its current forward projected onto XZ.
        Vector3 fwd = transform.forward;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.y = 0f; if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        _yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;

        // Pitch from pitchArm local rotation (X only).
        _pitch = ClampPitch(NormalizeAngle(pitchArm.localEulerAngles.x));

        // Ensure transforms start zero-roll:
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        pitchArm.localEulerAngles = new Vector3(_pitch, 0f, 0f);

        // Height offset on the arm (keep it local up)
        pitchArm.localPosition = new Vector3(0f, armHeight, 0f);

        // Start boom at target distance
        _currentDistance = Mathf.Max(0.01f, distance);
        cam.localPosition = new Vector3(0f, 0f, -_currentDistance);

        // Snap YawRig to pivot initially
        transform.position = pivot.position;
    }

    void OnDisable()
    {
        if (lookAction.action != null && lookAction.action.enabled)
            lookAction.action.Disable();
    }

    void LateUpdate()
    {
        if (!pivot) return;

        // 1) Follow pivot (position)
        transform.position = Vector3.SmoothDamp(transform.position, pivot.position, ref _followVel, followSmoothTime);

        // 2) Read look input (optional) with deadzone
        Vector2 raw = Vector2.zero;
        if (lookAction.action != null) raw = lookAction.action.ReadValue<Vector2>();
        Vector2 look = (raw.magnitude >= lookDeadzone) ? raw : Vector2.zero;

        // 3) Update target yaw/pitch
        _yaw += look.x * sensitivityYaw * Time.deltaTime;
        _pitch += (invertY ? look.y : -look.y) * sensitivityPitch * Time.deltaTime;
        _pitch = ClampPitch(_pitch);

        // 4) Smooth yaw (parent Y only) and pitch (child X only)
        float smoothYaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, _yaw, ref _yawVel, yawSmooth);
        float smoothPitch = Mathf.SmoothDampAngle(pitchArm.localEulerAngles.x, _pitch, ref _pitchVel, pitchSmooth);

        transform.rotation = Quaternion.Euler(0f, smoothYaw, 0f);           // Yaw only, roll=0
        pitchArm.localRotation = Quaternion.Euler(smoothPitch, 0f, 0f);     // Pitch only, roll=0

        // 5) Spring-arm collision test (from arm origin to desired camera pos)
        Vector3 armOrigin = pitchArm.position;
        Vector3 desiredCamWorld = armOrigin - pitchArm.forward * distance;  // -Z in arm space
        Vector3 dir = desiredCamWorld - armOrigin;
        float maxLen = dir.magnitude;
        Vector3 rayDir = (maxLen > 1e-4f) ? dir / maxLen : -pitchArm.forward;

        float targetLen = distance;
        if (Physics.SphereCast(armOrigin, collisionRadius, rayDir, out RaycastHit hit, maxLen, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            targetLen = Mathf.Max(hit.distance - collisionPadding, 0f);
            _currentDistance = Mathf.Min(_currentDistance, targetLen); // clamp down immediately
        }
        else
        {
            _currentDistance = Mathf.MoveTowards(_currentDistance, distance, distanceReturnSpeed * Time.deltaTime);
        }
        _currentDistance = Mathf.Clamp(_currentDistance, 0f, distance);

        // 6) Apply camera local position on -Z (no roll ever)
        cam.localPosition = new Vector3(0f, 0f, -_currentDistance);
    }

    // --- Helpers ---
    static float NormalizeAngle(float eulerX)
    {
        // Convert [0..360) to (-180..180]
        if (eulerX > 180f) eulerX -= 360f;
        return eulerX;
    }
    float ClampPitch(float p)
    {
        p = NormalizeAngle(p);
        return Mathf.Clamp(p, pitchLimits.x, pitchLimits.y);
    }
}
