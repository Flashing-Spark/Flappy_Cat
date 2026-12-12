using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[AddComponentMenu("Input/On-Screen Button (Action Only)")]
public class OnScreenButtonExposed : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler
{
    [Tooltip("Button action to drive (e.g., Player/Jump).")]
    public InputActionProperty buttonAction;

    static Gamepad _virtualPad;

    void OnEnable()
    {
        EnsureVirtualPad();
        if (buttonAction.action != null && !buttonAction.action.enabled) buttonAction.action.Enable();
        // Route this action to gamepad south by default (change if you like)
        TryBind(buttonAction.action, "<Gamepad>/buttonSouth");
    }

    void OnDisable()
    {
        if (buttonAction.action != null && buttonAction.action.enabled) buttonAction.action.Disable();
        if (_virtualPad != null)
        {
            InputSystem.QueueDeltaStateEvent(_virtualPad.buttonSouth, 0f);
            InputSystem.Update();
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (_virtualPad != null)
        {
            InputSystem.QueueDeltaStateEvent(_virtualPad.buttonSouth, 1f);
            InputSystem.Update();
        }
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (_virtualPad != null)
        {
            InputSystem.QueueDeltaStateEvent(_virtualPad.buttonSouth, 0f);
            InputSystem.Update();
        }
    }

    static void EnsureVirtualPad()
    {
        if (_virtualPad != null) return;
        _virtualPad = InputSystem.AddDevice<Gamepad>();
    }

    static void TryBind(InputAction action, string path)
    {
        if (action == null) return;
        if (action.bindings.Count == 0)
            action.ApplyBindingOverride(0, new InputBinding { overridePath = path });
        else
            action.ApplyBindingOverride(0, new InputBinding { overridePath = path });
    }
}