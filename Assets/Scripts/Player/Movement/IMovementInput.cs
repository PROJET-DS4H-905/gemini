using UnityEngine;

/// <summary>
/// Abstracts how movement is read on the current platform.
/// x = strafe right, y = forward, relative to the camera.
/// </summary>
public interface IMovementInput
{
    Vector2 ReadMovement();
}
