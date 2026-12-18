using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

/// <summary>
/// Right-controller thumbstick snap turning: one full tilt rotates the player rig
/// by 45 degrees (1/8 turn). The stick must return near center before turning again.
/// Bootstraps itself in XR builds; no scene setup needed.
/// </summary>
public class XRSnapTurn : MonoBehaviour
{
    private const float TurnAngle = 45f;
    private const float TiltThreshold = 0.7f;
    private const float ReleaseThreshold = 0.3f;

    private Transform rig;
    private Rigidbody body;
    private bool armed = true;
    private float pendingAngle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!XRSettings.isDeviceActive)
            return;

        var go = new GameObject("XRSnapTurn");
        DontDestroyOnLoad(go);
        go.AddComponent<XRSnapTurn>();
    }

    private void Start()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        rig = cam.transform.parent != null ? cam.transform.parent : cam.transform.root;
        body = rig.GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (rig == null)
            return;

        XRController controller = InputSystem.GetDevice<XRController>("RightHand");
        if (controller == null)
        {
            armed = true;
            return;
        }

        Vector2Control stick = controller.TryGetChildControl<Vector2Control>("primary2DAxis")
            ?? controller.TryGetChildControl<Vector2Control>("thumbstick");
        if (stick == null)
            return;

        float x = stick.ReadValue().x;

        if (armed)
        {
            if (x > TiltThreshold)
            {
                pendingAngle += TurnAngle; // tilt right = turn right
                armed = false;
            }
            else if (x < -TiltThreshold)
            {
                pendingAngle -= TurnAngle; // tilt left = turn left
                armed = false;
            }
        }
        else if (Mathf.Abs(x) < ReleaseThreshold)
        {
            armed = true;
        }
    }

    private void FixedUpdate()
    {
        if (Mathf.Abs(pendingAngle) < 0.01f)
            return;

        float angle = pendingAngle;
        pendingAngle = 0f;

        if (body != null)
            body.MoveRotation(Quaternion.AngleAxis(angle, Vector3.up) * body.rotation);
        else if (rig != null)
            rig.rotation = Quaternion.AngleAxis(angle, Vector3.up) * rig.rotation;
    }
}
