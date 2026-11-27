using System;
using NUnit.Framework.Internal;
using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class Card : MonoBehaviour
{
  [SerializeField] private GameObject text;
  [SerializeField] private GameObject subCanva;
  private new RectTransform transform;
  private int counter = 0;
  private Camera camera;

  void Start()
  {
    camera = Camera.main;
    transform = gameObject.transform.parent.GetComponent<RectTransform>();
  }
  void Update()
  {
    Debug.Log(transform.gameObject.activeSelf);
    if (transform.gameObject.activeSelf)
    {
      transform.rotation = camera.transform.rotation;
      Debug.Log(camera.transform.rotation);
    }
    text.GetComponent<TMPro.TMP_Text>().text = Convert.ToString(counter);
    counter += 1;
  }
  public void TestButton()
  {
    subCanva.SetActive(!subCanva.activeSelf);
    Debug.Log("acctuated button");
  }
}