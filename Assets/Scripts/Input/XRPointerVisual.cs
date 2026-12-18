using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Draws a simple laser pointer (line + hit dot) along the XR pointer ray.
/// Bootstraps itself in XR builds, so no scene setup is needed.
/// </summary>
[DefaultExecutionOrder(-50)]
public class XRPointerVisual : MonoBehaviour
{
    private const float MaxDistance = 8f;
    private const float LineWidth = 0.004f;
    private const float DotSize = 0.015f;

    private static readonly Color PointerColor = new Color(1f, 1f, 1f, 0.85f);

    private ISelectInput select;
    private LineRenderer lineRenderer;
    private Transform hitDot;
    private Material pointerMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!UnityEngine.XR.XRSettings.isDeviceActive)
            return;

        var go = new GameObject("XRPointerVisual");
        DontDestroyOnLoad(go);
        go.AddComponent<XRPointerVisual>();
    }

    private void Awake()
    {
        select = SelectInputFactory.Create();

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        pointerMaterial = new Material(shader) { color = PointerColor };

        var lineGO = new GameObject("Laser");
        lineGO.transform.SetParent(transform, false);
        lineRenderer = lineGO.AddComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = LineWidth;
        lineRenderer.endWidth = LineWidth * 0.5f;
        lineRenderer.material = pointerMaterial;
        lineRenderer.startColor = PointerColor;
        lineRenderer.endColor = new Color(PointerColor.r, PointerColor.g, PointerColor.b, 0.4f);
        lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;

        var dotGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotGO.name = "HitDot";
        dotGO.layer = LayerMask.NameToLayer("Ignore Raycast");
        Destroy(dotGO.GetComponent<Collider>());
        dotGO.transform.SetParent(transform, false);
        dotGO.transform.localScale = Vector3.one * DotSize;
        var dotRenderer = dotGO.GetComponent<Renderer>();
        dotRenderer.material = pointerMaterial;
        dotRenderer.shadowCastingMode = ShadowCastingMode.Off;
        dotRenderer.receiveShadows = false;
        hitDot = dotGO.transform;
    }

    private void LateUpdate()
    {
        Ray ray = select.GetPointerRay();
        if (ray.direction.sqrMagnitude < 1e-8f)
        {
            lineRenderer.enabled = false;
            hitDot.gameObject.SetActive(false);
            return;
        }

        Vector3 end = ray.origin + ray.direction * MaxDistance;
        bool hit = Physics.Raycast(ray, out RaycastHit hitInfo, MaxDistance, ~0, QueryTriggerInteraction.Ignore);
        if (hit)
            end = hitInfo.point;

        lineRenderer.enabled = true;
        lineRenderer.SetPosition(0, ray.origin);
        lineRenderer.SetPosition(1, end);

        hitDot.gameObject.SetActive(hit);
        if (hit)
            hitDot.position = hitInfo.point - ray.direction * (DotSize * 0.5f);
    }

    private void OnDestroy()
    {
        if (pointerMaterial != null)
            Destroy(pointerMaterial);
    }
}
