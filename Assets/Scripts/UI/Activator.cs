using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

public class Activator : MonoBehaviour
{
  [SerializeField] private float clickRange = 100f;
  private ISelectInput select;
  private Camera cam;
  [Tooltip("The GameObject to activate")]
  [SerializeField ]private GameObject go;

  void Start()
  {
    select = SelectInputFactory.Create();
    cam = Camera.main;
  }

  void Update()
  {
    if(cam == null)
      return;

    // Keep the pinch edge detection running even when the press is consumed by UI.
    bool pressed = select.WasPressedThisFrame;

    // Do not toggle the target when the click belongs to a UI element.
    if (CrosshairUIClicker.IsPointerOverUI
        || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
      return;

    if (pressed && Physics.Raycast(select.GetPointerRay(), out RaycastHit hit, clickRange) && hit.collider.gameObject == gameObject)
      go.SetActive(!go.activeSelf);
    }
}