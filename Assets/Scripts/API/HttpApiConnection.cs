using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Petit runner caché pour pouvoir lancer des coroutines depuis une classe
/// qui n'est pas elle-même un MonoBehaviour.
/// </summary>
internal sealed class HttpApiConnectionRunner : MonoBehaviour
{
}

/// <summary>
/// Implémentation HTTP de l'API : interroge GET /api/derniere
/// (topic + champ) toutes les secondes pour chaque abonnement.
/// </summary>
public class HttpApiConnection : IMessageConnection
{
  private const float PollIntervalSeconds = 1f;
  private const int RequestTimeoutSeconds = 5;

  private sealed class TopicSubscription
  {
    public string Topic;
    public int RefCount;
    public readonly List<string> Fields = new List<string>();
    public readonly Dictionary<string, JToken> LastValues = new Dictionary<string, JToken>();

    public bool AddField(string field)
    {
      if (Fields.Contains(field))
        return false;

      Fields.Add(field);
      return true;
    }
  }

  private readonly string apiUrl;
  private readonly Dictionary<string, TopicSubscription> subscriptions = new Dictionary<string, TopicSubscription>();

  private HttpApiConnectionRunner runner;
  private Coroutine pollRoutine;
  private bool isConnected;
  private bool disposed;

  public HttpApiConnection(string apiUrl)
  {
    this.apiUrl = apiUrl;
  }

  public bool IsConnected => isConnected && !disposed;

  public event Action Connected;
  public event Action Disconnected;
  public event Action<string, byte[]> MessageReceived;
  public event Action<string> Error;

  public void Connect()
  {
    if (disposed || isConnected)
      return;

    if (runner == null)
    {
      GameObject runnerObject = new GameObject("HttpApiConnection");
      runnerObject.hideFlags = HideFlags.HideAndDontSave;
      runner = runnerObject.AddComponent<HttpApiConnectionRunner>();
    }

    isConnected = true;
    Connected?.Invoke();

    if (!disposed && runner != null && pollRoutine == null)
      pollRoutine = runner.StartCoroutine(PollLoop());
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

    if (fields == null)
      return;

    foreach (string field in fields)
    {
      if (!string.IsNullOrEmpty(field))
        subscription.AddField(field);
    }
  }

  public void Unsubscribe(string topic)
  {
    if (string.IsNullOrEmpty(topic) || !subscriptions.TryGetValue(topic, out TopicSubscription subscription))
      return;

    subscription.RefCount--;
    if (subscription.RefCount > 0)
      return;

    subscriptions.Remove(topic);
  }

  public void Disconnect()
  {
    if (disposed)
      return;

    disposed = true;
    bool wasConnected = isConnected;
    isConnected = false;

    if (runner != null)
    {
      if (pollRoutine != null)
        runner.StopCoroutine(pollRoutine);

      UnityEngine.Object.Destroy(runner.gameObject);
      runner = null;
      pollRoutine = null;
    }

    subscriptions.Clear();

    if (wasConnected)
      Disconnected?.Invoke();
  }

  //-------------Polling-------------

  private IEnumerator PollLoop()
  {
    while (!disposed)
    {
      yield return PollOnce();

      if (disposed)
        yield break;

      yield return new WaitForSecondsRealtime(PollIntervalSeconds);
    }
  }

  private IEnumerator PollOnce()
  {
    List<TopicSubscription> snapshot = new List<TopicSubscription>(subscriptions.Values);

    foreach (TopicSubscription subscription in snapshot)
    {
      if (disposed)
        yield break;

      if (!IsActive(subscription))
        continue;

      if (subscription.Fields.Count == 0)
      {
        string rawBody = null;
        bool success = false;

        yield return FetchField(subscription.Topic, null, (ok, raw, token) =>
        {
          success = ok;
          rawBody = raw;
        });

        if (success && IsActive(subscription))
          Emit(subscription.Topic, Encoding.UTF8.GetBytes(rawBody ?? string.Empty));

        continue;
      }

      string[] fields = subscription.Fields.ToArray();
      bool anySuccess = false;

      foreach (string field in fields)
      {
        if (disposed || !IsActive(subscription))
          break;

        bool success = false;
        JToken token = null;

        yield return FetchField(subscription.Topic, field, (ok, raw, parsed) =>
        {
          success = ok;
          token = parsed;
        });

        if (!success)
          continue;

        subscription.LastValues[field] = ApiProtocol.ExtractFieldValue(token, field);
        anySuccess = true;
      }

      if (anySuccess && IsActive(subscription) && subscription.LastValues.Count > 0)
      {
        JObject payload = ApiProtocol.BuildPayload(subscription.LastValues);
        Emit(subscription.Topic, Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)));
      }
    }
  }

  private IEnumerator FetchField(string topic, string field, Action<bool, string, JToken> onComplete)
  {
    string url = ApiProtocol.BuildLatestUrl(apiUrl, topic, field);

    using (UnityWebRequest request = UnityWebRequest.Get(url))
    {
      request.timeout = RequestTimeoutSeconds;

      UnityWebRequestAsyncOperation operation;
      try
      {
        operation = request.SendWebRequest();
      }
      catch (Exception ex)
      {
        Error?.Invoke($"Requête API impossible ({url}) : {ex.Message}");
        onComplete?.Invoke(false, null, null);
        yield break;
      }

      yield return operation;

      if (disposed)
      {
        onComplete?.Invoke(false, null, null);
        yield break;
      }

      if (request.result != UnityWebRequest.Result.Success)
      {
        Error?.Invoke($"Requête API échouée ({url}) : {request.error}");
        onComplete?.Invoke(false, null, null);
        yield break;
      }

      string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;

      JToken token;
      try
      {
        token = string.IsNullOrEmpty(body) ? JValue.CreateNull() : JToken.Parse(body);
      }
      catch (Exception ex)
      {
        Error?.Invoke($"Réponse API illisible ({url}) : {ex.Message}");
        onComplete?.Invoke(false, body, null);
        yield break;
      }

      onComplete?.Invoke(true, body, token);
    }
  }

  private bool IsActive(TopicSubscription subscription)
  {
    return subscription != null
           && subscriptions.TryGetValue(subscription.Topic, out TopicSubscription current)
           && ReferenceEquals(current, subscription)
           && current.RefCount > 0;
  }

  private void Emit(string topic, byte[] payload)
  {
    MessageReceived?.Invoke(topic, payload);
  }
}
