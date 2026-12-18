using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Hands;

/// <summary>
/// XR select: right controller trigger ray, with a hand-tracking pinch fallback.
/// Resolves the active device each frame (controller first, then hands).
/// </summary>
public class XRSelectInput : ISelectInput
{
    private const float PinchDistanceMeters = 0.025f; // thumb tip <-> index tip

    private readonly InputAction triggerAction;
    private bool wasPinching;

    public XRSelectInput()
    {
        triggerAction = new InputAction(type: InputActionType.Button, binding: "<XRController>{RightHand}/triggerPressed");
        triggerAction.Enable();
    }

    public bool WasPressedThisFrame
    {
        get
        {
            if (GetController() != null)
                return triggerAction.WasPressedThisFrame();

            // No controller: use hand pinch with edge detection.
            bool pinching = IsPinching();
            bool pressed = pinching && !wasPinching;
            wasPinching = pinching;
            return pressed;
        }
    }

    public bool IsPressed
    {
        get
        {
            if (GetController() != null)
                return triggerAction.IsPressed();

            return IsPinching();
        }
    }

    public Ray GetPointerRay()
    {
        XRController ctrl = GetController();
        if (ctrl != null)
        {
            // Prefer the controller's aim ("pointer") pose for pointing; fall back to the grip pose.
            // Look the controls up untyped: OpenXR and Input System both define a PoseControl class,
            // and the concrete type depends on build defines, so a typed cast can fail at runtime.
            Vector3 localPosition;
            Quaternion localRotation;
            InputControl pointer = ctrl.TryGetChildControl("pointer");
            Vector3Control pointerPosition = pointer?.TryGetChildControl<Vector3Control>("position");
            QuaternionControl pointerRotation = pointer?.TryGetChildControl<QuaternionControl>("rotation");

            if (pointerPosition != null && pointerRotation != null)
            {
                localPosition = pointerPosition.ReadValue();
                localRotation = pointerRotation.ReadValue();
            }
            else
            {
                localPosition = ctrl.devicePosition.ReadValue();
                localRotation = ctrl.deviceRotation.ReadValue();
            }

            return ToWorldRay(localPosition, localRotation * Vector3.forward);
        }

        if (TryGetHandAim(out Ray handRay))
            return ToWorldRay(handRay.origin, handRay.direction);

        // Fallback: aim from the camera center when no controller/hand is available.
        Camera cam = Camera.main;
        return cam != null ? new Ray(cam.transform.position, cam.transform.forward) : new Ray();
    }

    /// <summary>
    /// Input System XR poses (headset, controllers, hand joints) are in tracking space,
    /// relative to the play origin. The camera is driven as a child of the player rig
    /// (see HeadTrackedLookInput), so controller and hand poses have to go through the
    /// same parent transform to end up in the rendered world.
    /// </summary>
    private static Ray ToWorldRay(Vector3 localPosition, Vector3 localDirection)
    {
        Camera cam = Camera.main;
        Transform trackingSpace = cam != null ? cam.transform.parent : null;

        if (trackingSpace == null)
            return new Ray(localPosition, localDirection.normalized);

        return new Ray(
            trackingSpace.TransformPoint(localPosition),
            trackingSpace.TransformDirection(localDirection).normalized);
    }

    private static XRController GetController()
        => InputSystem.GetDevice<XRController>("RightHand");

    private static bool IsPinching()
    {
        foreach (XRHandSubsystem subsystem in GetRunningHandSubsystems())
        {
            if (!subsystem.rightHand.isTracked)
                continue;

            if (subsystem.rightHand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip) &&
                subsystem.rightHand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip))
                return Vector3.Distance(indexTip.position, thumbTip.position) < PinchDistanceMeters;
        }
        return false;
    }

    private static bool TryGetHandAim(out Ray ray)
    {
        foreach (XRHandSubsystem subsystem in GetRunningHandSubsystems())
        {
            if (!subsystem.rightHand.isTracked)
                continue;

            if (subsystem.rightHand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip) &&
                subsystem.rightHand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip))
            {
                Vector3 origin = (indexTip.position + thumbTip.position) * 0.5f;
                ray = new Ray(origin, indexTip.forward);
                return true;
            }
        }

        ray = default;
        return false;
    }

    private static List<XRHandSubsystem> GetRunningHandSubsystems()
    {
        var subs = new List<XRHandSubsystem>();
        SubsystemManager.GetSubsystems(subs);
        subs.RemoveAll(s => s == null || !s.running);
        return subs;
    }
}
