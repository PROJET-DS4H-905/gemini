using Unity.XR.CoreUtils;
using UnityEngine;

public class VideoToggle : MonoBehaviour
{
  [SerializeField] private GameObject rawImage;

  public void Toggle()
  {
    rawImage.SetActive(!rawImage.activeSelf);
  }
}