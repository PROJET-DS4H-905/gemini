using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Mathematics;
using System.Reflection.Metadata;
using Newtonsoft.Json.Linq;

public class Subscriber : MonoBehaviour {

  [System.Serializable]
  public struct DesiredValue
  {
    [Tooltip("Nom technique du champ dans le JSON (peut être un chemin, ex : buse.temp).")]
    public string technicalName;

    [Tooltip("Nom affiché à l'écran. Vide = dernier segment du nom technique.")]
    public string displayName;
  }

  [SerializeField] private Connector connector;
  [SerializeField] private DesiredValue[] desiredValues;
  private Coroutine waitRoutine;
  private bool logicStarted;
  [SerializeField] private TMPro.TMP_Text textField;
  private volatile string pendingText;

  public string topic;

  private string FullTopic => connector != null ? connector.ResolveTopic(topic) : topic;

//-------------Unity LifeCycles-------------
  private void OnEnable()
  {
    if (logicStarted) return;                 // don't re-run
    waitRoutine = StartCoroutine(WaitForMqtt());
  }

  private void OnDestroy()
  {
    if (connector == null || connector.Connection == null)
      return;

    connector.OnConnected -= InitSubscriber;
    connector.Connection.MessageReceived -= OnMessageReceived;
    connector.Connection.Unsubscribe(FullTopic);
  }

  private void Update()
  {
    // OnMessageReceived peut tourner sur le thread M2Mqtt ; on applique ici, sur le main thread.
    if (pendingText == null || textField == null)
      return;

    string text = pendingText;
    pendingText = null;
    textField.text = text;
  }

//-------------Class Functions-------------

  private void InitSubscriber()
  {
    if (logicStarted || connector == null || connector.Connection == null)
      return;

    logicStarted = true;

    // L'abonnement est en place : on n'a plus besoin de l'événement de connexion.
    connector.OnConnected -= InitSubscriber;

    connector.Connection.MessageReceived += OnMessageReceived;
    connector.Connection.Subscribe(FullTopic, GetTechnicalNames());
  }

  private string[] GetTechnicalNames()
  {
    if (desiredValues == null)
      return null;

    var names = new List<string>(desiredValues.Length);
    foreach (DesiredValue entry in desiredValues)
    {
      if (!string.IsNullOrEmpty(entry.technicalName))
        names.Add(entry.technicalName);
    }
    return names.ToArray();
  }

  void OnMessageReceived(string receivedTopic, byte[] payload)
  {
    // Check if the topic is the desired one
    if (FullTopic != receivedTopic) return;

    string msg = Encoding.UTF8.GetString(payload);

    Debug.Log($"Subscriber recieved [{receivedTopic}] {msg}");

    if (textField == null) return;

    try
    {
      // var data = JsonConvert.DeserializeObject<Dictionary<string, object>>(msg);
      var data = JToken.Parse(msg);
      if (data == null) return;

      var sb = new StringBuilder();
      foreach (DesiredValue entry in desiredValues)
      {
        string keyString = entry.technicalName;
        if (string.IsNullOrEmpty(keyString))
          continue;

        string[] parts = keyString.Split('.');
        JToken token = data;
        bool found = true;

        for (int i = 0; i < parts.Length; i++)
        {
          if (token is JObject obj && obj.TryGetValue(parts[i], out var next))
            token = next;
          else
          {
            found = false;
            break;
          }
        }

        string last = parts[parts.Length - 1];
        string label = string.IsNullOrEmpty(entry.displayName) ? last : entry.displayName;
        sb.AppendLine($"{label}: {(found ? token.ToString() : "<not found>")}");
      }
      pendingText = sb.ToString();
    }
    catch (System.Exception ex)
    {
      Debug.LogWarning("Erreur de parsing JSON : " + ex.Message);
    }
  }

//-------------Coroutine-------------
  private IEnumerator WaitForMqtt()
  {
    // 1) Wait until the connector and its connection exist (secrets loading is async on WebGL).
    while (connector == null || connector.Connection == null)
      yield return null;

    // 2) Attach first, then check: avoids missing a connection that completes during setup.
    connector.OnConnected += InitSubscriber;

    if (connector.Connection.IsConnected)
      InitSubscriber();
  }
}
