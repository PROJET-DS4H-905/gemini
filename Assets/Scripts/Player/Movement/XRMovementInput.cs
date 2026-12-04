using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

/// <summary>
/// XR movement: the left controller thumbstick, with the right controller as a
/// fallback when no left-hand controller is present.
/// </summary>
public class XRMovementInput : IMovementInput
{
    private const float StickDeadZone = 0.125f;

    public Vector2 ReadMovement()
    {
        XRController leftController = InputSystem.GetDevice<XRController>("LeftHand");
        if (leftController != null)
            return ApplyDeadZone(ReadThumbstick(leftController), StickDeadZone);

        XRController rightController = InputSystem.GetDevice<XRController>("RightHand");
        return ApplyDeadZone(ReadThumbstick(rightController), StickDeadZone);
    }

    private static Vector2 ReadThumbstick(XRController controller)
    {
        if (controller == null)
            return Vector2.zero;

        Vector2Control stick = controller.TryGetChildControl<Vector2Control>("primary2DAxis")
            ?? controller.TryGetChildControl<Vector2Control>("thumbstick");

        return stick != null ? stick.ReadValue() : Vector2.zero;
    }

    private static Vector2 ApplyDeadZone(Vector2 value, float deadZone)
    {
        float magnitude = value.magnitude;
        if (magnitude <= deadZone)
            return Vector2.zero;

        float scaledMagnitude = (magnitude - deadZone) / (1f - deadZone);
        return value / magnitude * scaledMagnitude;
    }
}
