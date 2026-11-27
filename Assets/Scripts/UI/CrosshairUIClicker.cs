using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// Routes the existing <see cref="ISelectInput"/> pointer ray (mouse/touch/controller/hand) into Unity UI.
/// A <see cref="TrackedDeviceRaycaster"/> is added to every world-space Canvas at runtime, so no per-canvas
/// setup is needed. Hover, press and click events are dispatched with <see cref="ExecuteEvents"/>, which makes
/// standard Buttons (including TextMesh Pro buttons) behave normally.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)] // before EventSystem.Update and the world-click scripts (Activator/InfoCard)
public class CrosshairUIClicker : MonoBehaviour
{
    private const int PointerId = -4242;
    private const float OverlayProjectionDistance = 10f;
    private const float DoubleClickTime = 0.3f;

    [Tooltip("Maximum distance (in world units) at which UI can be clicked.")]
    [SerializeField] private float maxDistance = 100f;

    [Tooltip("How often (in seconds) to look for newly created canvases.")]
    [SerializeField] private float rescanIntervalSeconds = 1f;

    [Tooltip("Disable the EventSystem's InputSystemUIInputModule while this component drives UI input.")]
    [SerializeField] private bool disableInputModuleWhileDriving = true;

    /// <summary>True while the pointer ray is over any canvas graphic (interactive or not).</summary>
    public static bool IsPointerOverUI { get; private set; }

    private sealed class CanvasEntry
    {
        public Canvas canvas;
        public TrackedDeviceRaycaster trackedRaycaster;
        public GraphicRaycaster graphicRaycaster;
    }

    private readonly List<CanvasEntry> entries = new List<CanvasEntry>();
    private readonly List<RaycastResult> hits = new List<RaycastResult>();

    private EventSystem eventSystem;
    private InputSystemUIInputModule uiInputModule;
    private ISelectInput select;
    private ExtendedPointerEventData pointerData;
    private Camera mainCamera;

    private GameObject hoveredEnterHandler;
    private GameObject hoveredExitHandler;
    private GameObject pressedPointerPress;
    private GameObject pressedPointerClick;
    private bool pressed;
    private bool driving;
    private bool wasDriving;
    private bool disabledModuleByUs;
    private float nextRescanTime;
    private Vector2 lastPosition;
    private bool hasLastPosition;

    private void Awake()
    {
        eventSystem = GetComponent<EventSystem>();
        if (eventSystem == null)
            eventSystem = EventSystem.current;

        if (eventSystem != null)
            uiInputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
    }

    private void Start()
    {
        if (eventSystem == null)
        {
            Debug.LogWarning("CrosshairUIClicker needs an EventSystem in the scene. UI clicking is disabled.", this);
            enabled = false;
            return;
        }

        select = SelectInputFactory.Create();
        pointerData = new ExtendedPointerEventData(eventSystem);
        mainCamera = Camera.main;
        RescanCanvases();
    }

    private void Update()
    {
        if (eventSystem == null || pointerData == null || select == null)
            return;

        driving = XRSettings.isDeviceActive || Cursor.lockState == CursorLockMode.Locked;

        if (driving != wasDriving)
        {
            if (driving)
            {
                // Take exclusive ownership before sending our first enter event.
                SetNativeInputModuleEnabled(!disableInputModuleWhileDriving);
                RescanCanvases();
            }
            else
            {
                // Release our hover before the native module starts hovering again.
                ClearInteraction();
                SetNativeInputModuleEnabled(true);
            }

            wasDriving = driving;
        }

        if (!driving)
        {
            IsPointerOverUI = false;
            hasLastPosition = false;
            return;
        }

        if (Time.unscaledTime >= nextRescanTime)
        {
            nextRescanTime = Time.unscaledTime + Mathf.Max(0.1f, rescanIntervalSeconds);
            RescanCanvases();
        }

        Ray ray = select.GetPointerRay();
        if (ray.direction.sqrMagnitude < 1e-8f)
        {
            pointerData.pointerCurrentRaycast = default;
            IsPointerOverUI = false;
            ClearHover();
            UpdatePress(default);
            return;
        }

        RaycastResult hit = RaycastCanvases(ray);
        IsPointerOverUI = hit.isValid;
        UpdateHover(hit);
        UpdatePress(hit);
    }

    private void OnDisable()
    {
        // Dispatch exit/up while the scene is alive; just drop the state during teardown.
        if (Application.isPlaying && eventSystem != null)
            ClearInteraction();
        else
            ResetInteractionState();

        SetNativeInputModuleEnabled(true);
        IsPointerOverUI = false;
        wasDriving = false;
    }

    /// <summary>
    /// Adds/refreshes a raycaster on every Canvas in the scene. World-space (and screen-space-camera)
    /// canvases use the Input System's TrackedDeviceRaycaster, which accepts a 3D ray; overlay canvases
    /// keep using their GraphicRaycaster.
    /// </summary>
    private void RescanCanvases()
    {
        entries.Clear();

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        Camera activeCamera = Camera.main;

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null)
                continue;

            var entry = new CanvasEntry { canvas = canvas };
            Canvas root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;

            if (root.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
                if (raycaster == null && HasRaycastTargetGraphic(canvas))
                    raycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();

                entry.graphicRaycaster = raycaster;
            }
            else
            {
                if (canvas.worldCamera == null && activeCamera != null)
                    canvas.worldCamera = activeCamera;

                TrackedDeviceRaycaster raycaster = canvas.GetComponent<TrackedDeviceRaycaster>();
                if (raycaster == null)
                    raycaster = canvas.gameObject.AddComponent<TrackedDeviceRaycaster>();

                raycaster.ignoreReversedGraphics = true;
                raycaster.maxDistance = maxDistance;
                entry.trackedRaycaster = raycaster;
            }

            if (entry.trackedRaycaster != null || entry.graphicRaycaster != null)
                entries.Add(entry);
        }
    }

    private static bool HasRaycastTargetGraphic(Canvas canvas)
    {
        Graphic[] graphics = canvas.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i].raycastTarget)
                return true;
        }

        return false;
    }

    private RaycastResult RaycastCanvases(Ray ray)
    {
        hits.Clear();

        pointerData.pointerId = PointerId;
        pointerData.pointerType = UIPointerType.Tracked;
        pointerData.button = PointerEventData.InputButton.Left;
        pointerData.displayIndex = 0;
        pointerData.trackedDevicePosition = ray.origin;
        pointerData.trackedDeviceOrientation = Quaternion.LookRotation(ray.direction);

        if (mainCamera == null)
            mainCamera = Camera.main;

        // Overlay canvases are screen-space, so project a point along the ray to get the pointer position.
        // For a camera-origin ray (mouse/touch) this round-trips to the original pointer position.
        bool hasOverlayPoint = false;
        Vector2 overlayPoint = Vector2.zero;
        if (mainCamera != null)
        {
            Vector3 screenPoint = mainCamera.WorldToScreenPoint(ray.GetPoint(OverlayProjectionDistance));
            if (screenPoint.z > 0f)
            {
                overlayPoint = new Vector2(screenPoint.x, screenPoint.y);
                hasOverlayPoint = true;
            }
        }

        pointerData.position = hasOverlayPoint ? overlayPoint : Vector2.zero;

        for (int i = 0; i < entries.Count; i++)
        {
            CanvasEntry entry = entries[i];
            if (entry.canvas == null || !entry.canvas.isActiveAndEnabled)
                continue;

            if (entry.trackedRaycaster != null)
            {
                if (!entry.trackedRaycaster.isActiveAndEnabled)
                    continue;

                int start = hits.Count;
                entry.trackedRaycaster.Raycast(pointerData, hits);

                // TrackedDeviceRaycaster considers every Graphic, including decorative non-raycast targets.
                for (int j = hits.Count - 1; j >= start; j--)
                {
                    RaycastResult result = hits[j];
                    Graphic graphic = result.gameObject != null ? result.gameObject.GetComponent<Graphic>() : null;
                    if (graphic == null || !graphic.raycastTarget)
                    {
                        hits.RemoveAt(j);
                        continue;
                    }

                    // TrackedDeviceRaycaster leaves these at their defaults; the shared comparer needs them.
                    result.sortingLayer = entry.canvas.sortingLayerID;
                    result.sortingOrder = entry.canvas.sortingOrder;
                    result.displayIndex = 0;
                    hits[j] = result;
                }
            }
            else if (hasOverlayPoint && entry.graphicRaycaster != null && entry.graphicRaycaster.isActiveAndEnabled)
            {
                entry.graphicRaycaster.Raycast(pointerData, hits);
            }
        }

        RaycastResult best = default;
        if (hits.Count > 0)
        {
            hits.Sort(CompareRaycastResults);
            best = hits[0];
        }

        pointerData.pointerCurrentRaycast = best;

        if (best.isValid)
        {
            pointerData.position = best.screenPosition;
            pointerData.delta = hasLastPosition ? pointerData.position - lastPosition : Vector2.zero;
            lastPosition = pointerData.position;
            hasLastPosition = true;
        }
        else
        {
            pointerData.delta = Vector2.zero;
        }

        return best;
    }

    /// <summary>
    /// Same ordering as UnityEngine.EventSystems.EventSystem.RaycastComparer (which is private).
    /// </summary>
    private static int CompareRaycastResults(RaycastResult lhs, RaycastResult rhs)
    {
        if (lhs.module != rhs.module)
        {
            Camera lhsCamera = lhs.module != null ? lhs.module.eventCamera : null;
            Camera rhsCamera = rhs.module != null ? rhs.module.eventCamera : null;
            if (lhsCamera != null && rhsCamera != null && lhsCamera.depth != rhsCamera.depth)
                return lhsCamera.depth < rhsCamera.depth ? 1 : -1;

            int lhsSortPriority = lhs.module != null ? lhs.module.sortOrderPriority : int.MinValue;
            int rhsSortPriority = rhs.module != null ? rhs.module.sortOrderPriority : int.MinValue;
            if (lhsSortPriority != rhsSortPriority)
                return rhsSortPriority.CompareTo(lhsSortPriority);

            int lhsRenderPriority = lhs.module != null ? lhs.module.renderOrderPriority : int.MinValue;
            int rhsRenderPriority = rhs.module != null ? rhs.module.renderOrderPriority : int.MinValue;
            if (lhsRenderPriority != rhsRenderPriority)
                return rhsRenderPriority.CompareTo(lhsRenderPriority);
        }

        if (lhs.sortingLayer != rhs.sortingLayer)
        {
            int rhsLayer = SortingLayer.GetLayerValueFromID(rhs.sortingLayer);
            int lhsLayer = SortingLayer.GetLayerValueFromID(lhs.sortingLayer);
            return rhsLayer.CompareTo(lhsLayer);
        }

        if (lhs.sortingOrder != rhs.sortingOrder)
            return rhs.sortingOrder.CompareTo(lhs.sortingOrder);

        bool sameRootRaycaster = (lhs.module == null && rhs.module == null)
            || (lhs.module != null && rhs.module != null && lhs.module.rootRaycaster == rhs.module.rootRaycaster);
        if (lhs.depth != rhs.depth && sameRootRaycaster)
            return rhs.depth.CompareTo(lhs.depth);

        if (lhs.distance != rhs.distance)
            return lhs.distance.CompareTo(rhs.distance);

        return lhs.index.CompareTo(rhs.index);
    }

    private void UpdateHover(RaycastResult hit)
    {
        GameObject hitGameObject = hit.isValid ? hit.gameObject : null;
        GameObject enterHandler = hitGameObject != null
            ? ExecuteEvents.GetEventHandler<IPointerEnterHandler>(hitGameObject)
            : null;

        pointerData.pointerEnter = hitGameObject;

        // Compare handlers rather than raw hits so moving between a button's label and its
        // background image does not flicker the highlighted state.
        if (enterHandler == hoveredEnterHandler)
            return;

        if (hoveredExitHandler != null)
            ExecuteEvents.Execute(hoveredExitHandler, pointerData, ExecuteEvents.pointerExitHandler);

        hoveredEnterHandler = enterHandler;
        hoveredExitHandler = hitGameObject != null
            ? ExecuteEvents.GetEventHandler<IPointerExitHandler>(hitGameObject)
            : null;

        if (hoveredEnterHandler != null)
            ExecuteEvents.Execute(hoveredEnterHandler, pointerData, ExecuteEvents.pointerEnterHandler);
    }

    private void ClearHover()
    {
        if (hoveredExitHandler != null && pointerData != null)
            ExecuteEvents.Execute(hoveredExitHandler, pointerData, ExecuteEvents.pointerExitHandler);

        hoveredEnterHandler = null;
        hoveredExitHandler = null;

        if (pointerData != null)
            pointerData.pointerEnter = null;
    }

    private void UpdatePress(RaycastResult hit)
    {
        bool pressedThisFrame = select.WasPressedThisFrame;
        bool isPressed = select.IsPressed;

        if (pressedThisFrame && !pressed)
        {
            BeginPress(hit);
            pressed = true;

            // A tap can start and end within the same frame.
            if (!isPressed)
            {
                EndPress(hit);
                pressed = false;
            }

            return;
        }

        if (pressed && !isPressed)
        {
            EndPress(hit);
            pressed = false;
        }
    }

    private void BeginPress(RaycastResult hit)
    {
        GameObject hitGameObject = hit.isValid ? hit.gameObject : null;

        pointerData.pressPosition = pointerData.position;
        pointerData.pointerPressRaycast = hit;
        pointerData.eligibleForClick = true;
        pointerData.useDragThreshold = true;
        pointerData.dragging = false;
        pointerData.delta = Vector2.zero;

        GameObject pointerPressTarget = null;
        GameObject pointerClickTarget = null;
        if (hitGameObject != null)
        {
            pointerPressTarget = ExecuteEvents.ExecuteHierarchy(hitGameObject, pointerData, ExecuteEvents.pointerDownHandler);
            pointerClickTarget = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hitGameObject);

            // No press handler: fall back to whatever would receive the click.
            if (pointerPressTarget == null)
                pointerPressTarget = pointerClickTarget;
        }

        if (pointerPressTarget != null)
        {
            if (pointerPressTarget == pointerData.lastPress)
            {
                pointerData.clickCount = Time.unscaledTime - pointerData.clickTime < DoubleClickTime
                    ? pointerData.clickCount + 1
                    : 1;
            }
            else
            {
                pointerData.clickCount = 1;
            }

            pointerData.clickTime = Time.unscaledTime;
        }
        else
        {
            pointerData.clickCount = 0;
        }

        pointerData.pointerPress = pointerPressTarget;
        pointerData.rawPointerPress = hitGameObject;
        pointerData.pointerClick = pointerClickTarget;

        pointerData.pointerDrag = hitGameObject != null
            ? ExecuteEvents.GetEventHandler<IDragHandler>(hitGameObject)
            : null;

        if (pointerData.pointerDrag != null)
            ExecuteEvents.Execute(pointerData.pointerDrag, pointerData, ExecuteEvents.initializePotentialDrag);

        pressedPointerPress = pointerPressTarget;
        pressedPointerClick = pointerClickTarget;
    }

    private void EndPress(RaycastResult hit)
    {
        ExecuteEvents.Execute(pressedPointerPress, pointerData, ExecuteEvents.pointerUpHandler);

        GameObject hitGameObject = hit.isValid ? hit.gameObject : null;
        GameObject currentClickTarget = hitGameObject != null
            ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hitGameObject)
            : null;

        if (pressedPointerClick != null && pressedPointerClick == currentClickTarget && pointerData.eligibleForClick)
            ExecuteEvents.Execute(pressedPointerClick, pointerData, ExecuteEvents.pointerClickHandler);

        pointerData.eligibleForClick = false;
        pointerData.pointerPress = null;
        pointerData.rawPointerPress = null;
        pointerData.pointerClick = null;
        pointerData.pointerDrag = null;
        pointerData.dragging = false;

        pressedPointerPress = null;
        pressedPointerClick = null;
    }

    private void ClearInteraction()
    {
        if (pointerData == null)
            return;

        ClearHover();
        CancelPress();
        IsPointerOverUI = false;
        hasLastPosition = false;
    }

    private void ResetInteractionState()
    {
        hoveredEnterHandler = null;
        hoveredExitHandler = null;
        pressedPointerPress = null;
        pressedPointerClick = null;
        pressed = false;
        hasLastPosition = false;

        if (pointerData == null)
            return;

        pointerData.eligibleForClick = false;
        pointerData.pointerPress = null;
        pointerData.rawPointerPress = null;
        pointerData.pointerClick = null;
        pointerData.pointerDrag = null;
        pointerData.pointerEnter = null;
        pointerData.dragging = false;
    }

    private void CancelPress()
    {
        if (pressedPointerPress != null)
            ExecuteEvents.Execute(pressedPointerPress, pointerData, ExecuteEvents.pointerUpHandler);

        pointerData.eligibleForClick = false;
        pointerData.pointerPress = null;
        pointerData.rawPointerPress = null;
        pointerData.pointerClick = null;
        pointerData.pointerDrag = null;
        pointerData.dragging = false;

        pressedPointerPress = null;
        pressedPointerClick = null;
        pressed = false;
    }

    private void SetNativeInputModuleEnabled(bool enable)
    {
        if (uiInputModule == null)
            return;

        if (!enable)
        {
            if (uiInputModule.enabled)
            {
                uiInputModule.enabled = false;
                disabledModuleByUs = true;
            }
        }
        else if (disabledModuleByUs)
        {
            disabledModuleByUs = false;
            if (uiInputModule != null)
                uiInputModule.enabled = true;
        }
    }
}
