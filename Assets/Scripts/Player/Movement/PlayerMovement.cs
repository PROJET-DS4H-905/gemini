using UnityEngine;

/// <summary>
/// Rigidbody-based player locomotion. Movement direction is taken from the
/// camera yaw (so forward is always "where the camera is looking") while the
/// actual input comes from an <see cref="IMovementInput"/> chosen per platform.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody body;

    [Tooltip("Camera used as the movement reference. Auto-detected from a child camera if left empty.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 5f;
    [SerializeField, Min(0f)] private float acceleration = 25f;
    [SerializeField, Min(0f)] private float deceleration = 35f;

    [Header("Rigidbody")]
    [SerializeField] private bool freezeRotation = true;
    [SerializeField] private bool interpolate = true;

    private IMovementInput moveInputSource;
    private Vector2 moveInput;
    private Vector3 lastCameraForward = Vector3.forward;

    private void Reset()
    {
        body = GetComponent<Rigidbody>();

        Camera childCamera = GetComponentInChildren<Camera>();
        if (childCamera != null)
            cameraTransform = childCamera.transform;
    }

    private void Awake()
    {
        if (body == null)
            body = GetComponent<Rigidbody>();

        if (cameraTransform == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>();
            if (childCamera == null)
                childCamera = Camera.main;

            if (childCamera != null)
                cameraTransform = childCamera.transform;
        }

        if (cameraTransform != null)
            CacheCameraForward();
        else
            Debug.LogWarning("[PlayerMovement] No camera assigned or found; movement will use the player's forward axis.", this);

        if (body != null)
        {
            if (freezeRotation)
                body.constraints |= RigidbodyConstraints.FreezeRotation;

            if (interpolate)
                body.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    private void Start()
    {
        moveInputSource = MoveInputFactory.Create();
    }

    private void Update()
    {
        moveInput = moveInputSource != null ? moveInputSource.ReadMovement() : Vector2.zero;
    }

    private void FixedUpdate()
    {
        if (body == null || body.isKinematic)
            return;

        bool hasInput = moveInput.sqrMagnitude > 0.0001f;
        Vector3 targetVelocity = GetCameraRelativeDirection(moveInput) * moveSpeed;

        Vector3 velocity = body.linearVelocity;
        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);

        float rate = hasInput ? acceleration : deceleration;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * Time.fixedDeltaTime);

        body.linearVelocity = new Vector3(horizontalVelocity.x, velocity.y, horizontalVelocity.z);
    }

    private void OnDisable()
    {
        moveInput = Vector2.zero;

        if (body != null && !body.isKinematic)
        {
            Vector3 velocity = body.linearVelocity;
            body.linearVelocity = new Vector3(0f, velocity.y, 0f);
        }
    }

    private void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        acceleration = Mathf.Max(0f, acceleration);
        deceleration = Mathf.Max(0f, deceleration);
    }

    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        if (input.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        Transform reference = cameraTransform != null ? cameraTransform : transform;
        Vector3 forward = Vector3.ProjectOnPlane(reference.forward, Vector3.up);

        if (forward.sqrMagnitude > 0.0001f)
        {
            forward.Normalize();
            lastCameraForward = forward;
        }
        else
        {
            // Looking straight up/down: keep the last valid heading.
            forward = lastCameraForward;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = forward * input.y + right * input.x;

        return direction.sqrMagnitude > 1f ? direction.normalized : direction;
    }

    private void CacheCameraForward()
    {
        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
        if (forward.sqrMagnitude > 0.0001f)
            lastCameraForward = forward.normalized;
    }
}
