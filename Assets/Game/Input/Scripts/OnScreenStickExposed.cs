using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[AddComponentMenu("Input/On-Screen Stick (Actions Only)")]
public class OnScreenStickExposed : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [Header("Actions")]
    [Tooltip("Vector2 action that should receive the stick value (e.g., Player/Move).")]
    public InputActionProperty moveAction;
    [Tooltip("Button action for stick press (optional, e.g., Player/StickPress).")]
    public InputActionProperty pressAction;

    [Header("Stick Settings")]
    [Tooltip("How far the knob can move in pixels.")]
    public float movementRange = 60f;
    [Tooltip("Optional deadzone (normalized 0..1 of movementRange).")]
    public float deadzone = 0.1f;

    RectTransform _rect;
    Vector2 _startPos;
    int _pointerId = -1;

    // One shared virtual gamepad for all instances.
    static Gamepad _virtualPad;

    void Awake()
    {
        _rect = transform as RectTransform;
        if (_rect) _startPos = _rect.anchoredPosition;
    }

    void OnEnable()
    {
        EnsureVirtualGamepad();

        // Enable actions if assigned
        if (moveAction.action != null && !moveAction.action.enabled) moveAction.action.Enable();
        if (pressAction.action != null && !pressAction.action.enabled) pressAction.action.Enable();

        // Make sure these actions read from our virtual gamepad
        TryBindToVirtualGamepad(moveAction.action, "<Gamepad>/leftStick");
        TryBindToVirtualGamepad(pressAction.action, "<Gamepad>/leftStickPress");
    }

    void OnDisable()
    {
        _pointerId = -1;
        // Center knob & zero value
        if (_rect) _rect.anchoredPosition = _startPos;
        if (_virtualPad != null)
        {
            InputSystem.QueueDeltaStateEvent(_virtualPad.leftStick, Vector2.zero);
            InputSystem.QueueDeltaStateEvent(_virtualPad.leftStickButton, 0f);
            InputSystem.Update();
        }

        if (moveAction.action != null && moveAction.action.enabled) moveAction.action.Disable();
        if (pressAction.action != null && pressAction.action.enabled) pressAction.action.Disable();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (_pointerId != -1) return;
        _pointerId = e.pointerId;

        if (pressAction.action != null && _virtualPad != null)
        {
            InputSystem.QueueDeltaStateEvent(_virtualPad.leftStickButton, 1f);
            InputSystem.Update();
        }
        UpdateStick(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != _pointerId) return;
        UpdateStick(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != _pointerId) return;
        _pointerId = -1;

        if (_rect) _rect.anchoredPosition = _startPos;

        if (_virtualPad != null)
        {
            InputSystem.QueueDeltaStateEvent(_virtualPad.leftStick, Vector2.zero);
            if (pressAction.action != null)
                InputSystem.QueueDeltaStateEvent(_virtualPad.leftStickButton, 0f);
            InputSystem.Update();
        }
    }

    void UpdateStick(PointerEventData e)
    {
        if (_rect == null || _virtualPad == null) return;

        RectTransform parent = _rect.parent as RectTransform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parent, e.position, e.pressEventCamera, out var localPos);

        Vector2 delta = localPos - _startPos;
        delta = Vector2.ClampMagnitude(delta, movementRange);
        _rect.anchoredPosition = _startPos + delta;

        Vector2 v = (movementRange > 0.0001f) ? delta / movementRange : Vector2.zero;
        if (v.magnitude < deadzone) v = Vector2.zero;

        InputSystem.QueueDeltaStateEvent(_virtualPad.leftStick, v);
        InputSystem.Update();
    }

    static void EnsureVirtualGamepad()
    {
        if (_virtualPad != null) return;
        // Create a dedicated virtual gamepad if none exists
        _virtualPad = InputSystem.AddDevice<Gamepad>();
        InputSystem.SetDeviceUsage(_virtualPad, CommonUsages.LeftHand);
    }

    static void TryBindToVirtualGamepad(InputAction action, string path)
    {
        if (action == null) return;

        // If no bindings, add one; otherwise override first binding to our path.
        if (action.bindings.Count == 0)
            action.ApplyBindingOverride(0, new InputBinding { overridePath = path });
        else
            action.ApplyBindingOverride(0, new InputBinding { overridePath = path });
    }
}
