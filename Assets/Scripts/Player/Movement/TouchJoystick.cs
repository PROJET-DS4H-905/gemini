using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Floating virtual joystick for touch screens. A touch that starts in the
/// movement zone (left half of the screen) becomes a stick anchored at its
/// start position. The drag distance is normalised by a radius based on the
/// shorter screen side, so it works at any resolution.
/// </summary>
public class TouchJoystick
{
    private const float RadiusFraction = 0.12f;
    private const float DeadZone = 0.1f;

    public Vector2 Read()
    {
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen == null)
            return Vector2.zero;

        float radius = Mathf.Min(Screen.width, Screen.height) * RadiusFraction;
        if (radius <= 0f)
            return Vector2.zero;

        Vector2 stick = Vector2.zero;
        foreach (TouchControl touch in touchscreen.touches)
        {
            if (!touch.press.isPressed || !TouchInputZones.IsMovementTouch(touch))
                continue;

            Vector2 offset = touch.position.ReadValue() - touch.startPosition.ReadValue();
            Vector2 candidate = Vector2.ClampMagnitude(offset / radius, 1f);
            if (candidate.sqrMagnitude > stick.sqrMagnitude)
                stick = candidate;
        }

        return stick.sqrMagnitude < DeadZone * DeadZone ? Vector2.zero : stick;
    }
}
