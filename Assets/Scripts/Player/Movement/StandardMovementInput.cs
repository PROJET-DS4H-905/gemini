using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Non-XR movement: the project-wide "Player/Move" action (keyboard, gamepad,
/// joystick) combined with a floating virtual joystick on touch screens.
/// </summary>
public class StandardMovementInput : IMovementInput
{
    private const float StickDeadZone = 0.125f;

    private readonly InputAction moveAction;
    private readonly TouchJoystick touchJoystick = new TouchJoystick();

    public StandardMovementInput()
    {
        moveAction = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Player/Move")
            : null;

        if (moveAction != null)
            moveAction.Enable();
    }

    public Vector2 ReadMovement()
    {
        Vector2 deviceInput = moveAction != null
            ? moveAction.ReadValue<Vector2>()
            : ReadDevicesDirectly();

        deviceInput = ApplyDeadZone(deviceInput, StickDeadZone);

        Vector2 touchInput = touchJoystick.Read();
        return touchInput.sqrMagnitude > deviceInput.sqrMagnitude ? touchInput : deviceInput;
    }

    private static Vector2 ReadDevicesDirectly()
    {
        Vector2 value = Gamepad.current != null
            ? Gamepad.current.leftStick.ReadValue()
            : Vector2.zero;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return value;

        float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);

        Vector2 keyboardValue = new Vector2(x, y);
        if (keyboardValue.sqrMagnitude > 1f)
            keyboardValue.Normalize();

        return keyboardValue.sqrMagnitude > value.sqrMagnitude ? keyboardValue : value;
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
