using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Screen-space split shared by the touch controls: the left half drives
/// movement (virtual joystick) and the right half drives the camera.
/// </summary>
public static class TouchInputZones
{
    public const float MovementZoneWidthFraction = 0.5f;

    /// <summary>
    /// True when this touch started in the movement zone. Using the start
    /// position keeps a finger assigned to the same role until it is lifted.
    /// </summary>
    public static bool IsMovementTouch(TouchControl touch)
        => touch.startPosition.ReadValue().x < Screen.width * MovementZoneWidthFraction;

    /// <summary>
    /// Reads the combined delta of active touches that belong to the look zone.
    /// Returns true while any touch is active so touch deltas are not also
    /// picked up by the generic "Player/Look" action.
    /// </summary>
    public static bool TryReadLookDelta(out Vector2 delta)
    {
        delta = Vector2.zero;

        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen == null)
            return false;

        bool hasActiveTouch = false;
        foreach (TouchControl touch in touchscreen.touches)
        {
            if (!touch.press.isPressed)
                continue;

            hasActiveTouch = true;
            if (!IsMovementTouch(touch))
                delta += touch.delta.ReadValue();
        }

        return hasActiveTouch;
    }
}
