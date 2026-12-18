using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// Implémentation WebSocket (hypothétique) de l'API.
/// Après le handshake, le serveur pousse les messages ; à chaque abonnement
/// on envoie un message "subscribe" (voir ApiProtocol pour le format).
/// Tout ce qui est propre au protocole est centralisé dans ApiProtocol.
/// </summary>
public class WebSocketApiConnection : IMessageConnection
{
  private sealed class TopicSubscription
  {
    public string Topic;
    public int RefCount;
    // "" représente un abonnement au topic sans champ précis.
    public readonly HashSet<string> Fields = new HashSet<string>();
  }

  private readonly string apiUrl;
  private readonly IApiWebSocketTransport transport;
  private readonly Dictionary<string, TopicSubscription> subscriptions = new Dictionary<string, TopicSubscription>();
  private readonly Dictionary<string, JObject> latestValues = new Dictionary<string, JObject>();

  private bool isConnected;
  private bool connectRequested;
  private bool disposed;

  public WebSocketApiConnection(string apiUrl)
  {
    this.apiUrl = apiUrl;

    transport = CreateTransport();
    transport.Opened += HandleOpened;
    transport.MessageReceived += HandleMessage;
    transport.Error += HandleError;
    transport.Closed += HandleClosed;
  }

  public bool IsConnected => isConnected && !disposed;

  public event Action Connected;
  public event Action Disconnected;
  public event Action<string, byte[]> MessageReceived;
  public event Action<string> Error;

  public void Connect()
  {
    if (disposed || isConnected || connectRequested)
      return;

    connectRequested = true;
    transport.Connect(ApiProtocol.BuildWebSocketUrl(apiUrl));
  }

  public void Subscribe(string topic, string[] fields = null)
  {
    if (disposed || string.IsNullOrEmpty(topic))
      return;

    if (!subscriptions.TryGetValue(topic, out TopicSubscription subscription))
    {
      subscription = new TopicSubscription { Topic = topic };
      subscriptions[topic] = subscription;
    }

    subscription.RefCount++;

    if (fields == null || fields.Length == 0)
    {
      AddField(subscription, null);
      return;
    }

    bool added = false;
    foreach (string field in fields)
    {
      if (string.IsNullOrEmpty(field))
        continue;

      AddField(subscription, field);
      added = true;
    }

    if (!added)
      AddField(subscription, null);
  }

  public void Unsubscribe(string topic)
  {
    if (string.IsNullOrEmpty(topic) || !subscriptions.TryGetValue(topic, out TopicSubscription subscription))
      return;

    subscription.RefCount--;
    if (subscription.RefCount > 0)
      return;

    subscriptions.Remove(topic);
    latestValues.Remove(topic);

    if (!isConnected)
      return;

    foreach (string field in subscription.Fields)
      transport.Send(ApiProtocol.BuildUnsubscribeMessage(topic, NormalizeField(field)));
  }

  public void Disconnect()
  {
    if (disposed)
      return;

    disposed = true;
    bool wasConnected = isConnected;
    isConnected = false;
    connectRequested = false;

    transport.Opened -= HandleOpened;
    transport.MessageReceived -= HandleMessage;
    transport.Error -= HandleError;
    transport.Closed -= HandleClosed;
    transport.Close();

    subscriptions.Clear();
    latestValues.Clear();

    if (wasConnected)
      Disconnected?.Invoke();
  }

  //-------------Abonnements-------------

  private void AddField(TopicSubscription subscription, string field)
  {
    string key = field ?? string.Empty;
    if (!subscription.Fields.Add(key))
      return;

    if (isConnected)
      transport.Send(ApiProtocol.BuildSubscribeMessage(subscription.Topic, NormalizeField(field)));
  }

  private static string NormalizeField(string field)
  {
    return string.IsNullOrEmpty(field) ? null : field;
  }

  private void ReapplySubscriptions()
  {
    foreach (TopicSubscription subscription in subscriptions.Values)
    {
      foreach (string field in subscription.Fields)
        transport.Send(ApiProtocol.BuildSubscribeMessage(subscription.Topic, NormalizeField(field)));
    }
  }

  //-------------Événements du transport-------------

  private void HandleOpened()
  {
    if (disposed)
      return;

    connectRequested = false;
    isConnected = true;

    ReapplySubscriptions();
    Connected?.Invoke();
  }

  private void HandleClosed()
  {
    if (disposed)
      return;

    connectRequested = false;
    if (!isConnected)
      return;

    isConnected = false;
    Disconnected?.Invoke();
  }

  private void HandleError(string message)
  {
    if (disposed)
      return;

    connectRequested = false;
    Error?.Invoke(message);
  }

  private void HandleMessage(string raw)
  {
    if (disposed)
      return;

    ApiWebSocketMessage message = ApiProtocol.ParseWebSocketMessage(raw);
    if (message == null)
      return;

    string topic = message.Topic;
    if (string.IsNullOrEmpty(topic))
    {
      if (subscriptions.Count == 1)
      {
        foreach (string key in subscriptions.Keys)
        {
          topic = key;
          break;
        }
      }
      else
      {
        Error?.Invoke("Message WebSocket reçu sans topic.");
        return;
      }
    }

    if (message.IsFieldUpdate && !string.IsNullOrEmpty(message.Field))
    {
      if (!latestValues.TryGetValue(topic, out JObject values))
      {
        values = new JObject();
        latestValues[topic] = values;
      }

      ApiProtocol.SetFieldValue(values, message.Field, message.Payload);
      MessageReceived?.Invoke(topic, Encoding.UTF8.GetBytes(values.ToString(Formatting.None)));
      return;
    }

    MessageReceived?.Invoke(topic, ApiProtocol.SerializePayload(message.Payload));
  }

  private static IApiWebSocketTransport CreateTransport()
  {
#if UNITY_WEBGL && !UNITY_EDITOR
    return new JsWebSocketTransport();
#else
    return new ClientWebSocketTransport();
#endif
  }
}
