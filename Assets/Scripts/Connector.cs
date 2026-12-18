using System;
using System.Collections;
using System.Text;
using UnityEngine;

public class Connector : MonoBehaviour
{
  public event Action OnConnected;

  // [Header("MQTT Configuration")]
  // [SerializeField] private string publishTopic = "FABLAB_21_22/unity/test/out";
  // [SerializeField] private string messageToSend = "Bonjour de Unity 6.0 !";

  [Header("Mode de connexion")]
  [Tooltip("MQTT : broker MQTT. ApiHttp : polling GET /api/derniere. ApiWebSocket : WebSocket API (hypothétique).")]
  [SerializeField] private ConnectionMode connectionMode = ConnectionMode.ApiHttp;

  [Header("Configuration API")]
  [Tooltip("URL de l'API (la même que celle utilisée pour les identifiants MQTT).")]
  [SerializeField] private string apiUrl = "http://127.0.0.1:3000/credentials";

  [Header("Topics")]
  [Tooltip("Préfixe commun ajouté aux topics des Subscriber (ex : FABLAB_21_22).")]
  [SerializeField] private string topicPrefix = "FABLAB_21_22";

  [Header("Reconnexion automatique")]
  public float reconnectCheckInterval = 5f;

  public IMessageConnection Connection { get; private set; }

  public string TopicPrefix => topicPrefix;

  /// <summary>
  /// Construit le topic complet à partir du préfixe du Connector.
  /// Un topic déjà préfixé n'est pas préfixé une seconde fois.
  /// </summary>
  public string ResolveTopic(string topic)
  {
    string prefix = (topicPrefix ?? string.Empty).Trim().Trim('/');
    string value = (topic ?? string.Empty).Trim().TrimStart('/');

    if (string.IsNullOrEmpty(prefix))
      return value;

    if (string.IsNullOrEmpty(value))
      return prefix;

    if (value == prefix || value.StartsWith(prefix + "/", StringComparison.Ordinal))
      return value;

    return prefix + "/" + value;
  }

  private MqttMessageConnection mqttConnection;
  private MqttSecrets secrets;
  private float reconnectTimer = 0f;
  private string lastError;

//-------------Unity LifeCycles-------------
  void Awake()
  {
    Connection = CreateConnection();

    if (Connection == null)
      return;

    Connection.Connected += HandleConnected;
    Connection.Disconnected += HandleDisconnected;
    Connection.Error += HandleError;
  }

  IEnumerator Start()
  {
    if (connectionMode == ConnectionMode.Mqtt)
    {
      yield return MqttSecrets.LoadAsync(apiUrl, loaded => secrets = loaded);

      if (secrets == null)
        yield break;

      if (mqttConnection != null)
        mqttConnection.SetSecrets(secrets);

      ConnectToMqtt();
    }
    else if (Connection != null)
    {
      Connection.Connect();
    }
  }

  void Update()
  {
    if (Connection == null)
      return;

    if (connectionMode == ConnectionMode.Mqtt && secrets == null)
      return;

    reconnectTimer += Time.deltaTime;

    if (reconnectTimer >= reconnectCheckInterval)
    {
      reconnectTimer = 0f;

      if (!Connection.IsConnected)
      {
        Debug.LogWarning(connectionMode == ConnectionMode.Mqtt
          ? "Connexion MQTT perdue, tentative de reconnexion..."
          : "Connexion API perdue, tentative de reconnexion...");

        if (connectionMode == ConnectionMode.Mqtt)
          ConnectToMqtt();
        else
          Connection.Connect();
      }
    }
  }

  void OnDestroy()
  {
    if (Connection == null)
      return;

    Connection.Connected -= HandleConnected;
    Connection.Disconnected -= HandleDisconnected;
    Connection.Error -= HandleError;

    try
    {
      Connection.Disconnect();
      Debug.Log(connectionMode == ConnectionMode.Mqtt
        ? "Déconnecté du broker MQTT."
        : "Déconnecté de l'API.");
    }
    catch (Exception ex)
    {
      Debug.LogWarning("Erreur lors de la déconnexion : " + ex.Message);
    }

    Connection = null;
  }

//-------------Class Functions-------------
  IMessageConnection CreateConnection()
  {
    switch (connectionMode)
    {
      case ConnectionMode.Mqtt:
        mqttConnection = new MqttMessageConnection(MqttConnectionFactory.Create());
        return mqttConnection;

      case ConnectionMode.ApiWebSocket:
        return new WebSocketApiConnection(apiUrl);

      case ConnectionMode.ApiHttp:
      default:
        return new HttpApiConnection(apiUrl);
    }
  }

  void ConnectToMqtt()
  {
    if (secrets == null || Connection == null)
      return;

    Connection.Connect();
  }

  void HandleConnected()
  {
    lastError = null;
    Debug.Log(connectionMode == ConnectionMode.Mqtt
      ? "Connecté au broker MQTT !"
      : "Connecté à l'API !");

    OnConnected?.Invoke();

    if (Connection == null)
      return;

    // Connection.Publish(publishTopic, Encoding.UTF8.GetBytes(messageToSend), MqttQosLevel.AtLeastOnce, false);
    // Debug.Log("Message publié sur " + publishTopic + " : " + messageToSend);
  }

  void HandleDisconnected()
  {
    Debug.LogWarning(connectionMode == ConnectionMode.Mqtt
      ? "Connexion MQTT perdue, tentative de reconnexion..."
      : "Connexion API perdue, tentative de reconnexion...");
  }

  void HandleError(string message)
  {
    if (message == lastError)
      return;

    lastError = message;
    Debug.LogWarning(connectionMode == ConnectionMode.Mqtt
      ? "Erreur MQTT : " + message
      : "Erreur API : " + message);
  }
}
