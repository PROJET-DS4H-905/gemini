using UnityEngine.XR;

/// <summary>
/// Factory: picks the movement implementation for the current platform.
/// XR uses controller thumbsticks; everything else shares the project-wide
/// Player/Move action and the touch virtual joystick.
/// </summary>
public static class MoveInputFactory
{
    public static IMovementInput Create()
        => XRSettings.isDeviceActive ? new XRMovementInput() : new StandardMovementInput();
}
