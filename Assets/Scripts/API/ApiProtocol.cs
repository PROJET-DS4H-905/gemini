using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Message reçu du WebSocket de l'API (déjà normalisé).
/// </summary>
public sealed class ApiWebSocketMessage
{
  public string Topic;
  public string Field;
  public JToken Payload;
  public bool IsFieldUpdate;
}

/// <summary>
/// Regroupe tout ce qui dépend du protocole de l'API : construction des URLs,
/// noms des paramètres, format des messages WebSocket et lecture des réponses.
/// C'est le seul fichier à modifier quand l'API changera.
/// </summary>
public static class ApiProtocol
{
  public const string LatestEndpointPath = "/api/derniere";
  public const string WebSocketEndpointPath = "/api/ws";

  private const string TopicParameter = "topic";
  private const string FieldParameter = "champ";
  private const string ActionProperty = "action";
  private const string TopicProperty = "topic";
  private const string SubscribeAction = "subscribe";
  private const string UnsubscribeAction = "unsubscribe";

  // Clés dans lesquelles l'API pourrait envelopper la valeur d'un champ.
  private static readonly string[] ValueWrapperKeys =
  {
    "valeur", "value", "derniere", "last", "data", "result", "resultat"
  };

  // Clés contenant un payload complet de message.
  private static readonly string[] PayloadKeys =
  {
    "payload", "message", "data"
  };

  //-------------URLs-------------

  /// <summary>
  /// Construit l'URL de GET /api/derniere?topic=...&amp;champ=...
  /// L'URL configurée dans le Connector est celle du serveur (ex: .../credentials) :
  /// on garde uniquement son origine pour appeler /api/derniere.
  /// </summary>
  public static string BuildLatestUrl(string apiUrl, string topic, string field)
  {
    field = AdaptField(field);

    string baseUrl = BuildHttpBaseUrl(apiUrl);
    StringBuilder query = new StringBuilder();
    query.Append(TopicParameter).Append('=').Append(Uri.EscapeDataString(topic ?? string.Empty));

    if (!string.IsNullOrEmpty(field))
      query.Append('&').Append(FieldParameter).Append('=').Append(Uri.EscapeDataString(field));
    Debug.Log(query);
    return baseUrl + LatestEndpointPath + "?" + query;
  }

  /// <summary>
  /// Construit l'URL WebSocket à partir de la même URL configurée.
  /// Hypothética : le chemin /api/ws est à adapter quand l'API WebSocket existera.
  /// </summary>
  public static string BuildWebSocketUrl(string apiUrl)
  {
    Uri baseUri = BuildBaseUri(apiUrl);
    UriBuilder builder = new UriBuilder(baseUri);

    bool secure = string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                  || string.Equals(baseUri.Scheme, "wss", StringComparison.OrdinalIgnoreCase);

    builder.Scheme = secure ? "wss" : "ws";
    builder.Path = WebSocketEndpointPath;
    builder.Query = string.Empty;

    return builder.Uri.ToString();
  }

  private static string AdaptField(string field)
  {
    return field.Replace(".","_");
  }

  private static Uri BuildBaseUri(string apiUrl)
  {
    string trimmed = (apiUrl ?? string.Empty).Trim();
    if (string.IsNullOrEmpty(trimmed))
      trimmed = "http://127.0.0.1:3000";

    Uri uri;
    if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri))
      uri = new Uri("http://" + trimmed);

    // On ne garde que schéma + hôte + port : les endpoints de l'API sont à la racine.
    return new Uri(uri.GetLeftPart(UriPartial.Authority));
  }

  private static string BuildHttpBaseUrl(string apiUrl)
  {
    Uri baseUri = BuildBaseUri(apiUrl);

    bool secure = string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                  || string.Equals(baseUri.Scheme, "wss", StringComparison.OrdinalIgnoreCase);

    return (secure ? "https" : "http") + "://" + baseUri.Authority;
  }

  //-------------WebSocket (hypothétique)-------------

  public static string BuildSubscribeMessage(string topic, string field)
  {
    return BuildSubscriptionMessage(SubscribeAction, topic, field);
  }

  public static string BuildUnsubscribeMessage(string topic, string field)
  {
    return BuildSubscriptionMessage(UnsubscribeAction, topic, field);
  }

  private static string BuildSubscriptionMessage(string action, string topic, string field)
  {
    JObject message = new JObject
    {
      [ActionProperty] = action,
      [TopicProperty] = topic ?? string.Empty
    };

    if (!string.IsNullOrEmpty(field))
      message[FieldParameter] = field;

    return message.ToString(Formatting.None);
  }

  /// <summary>
  /// Normalise un message WebSocket. Formats imaginés :
  /// { "topic": "...", "payload": { ... } }
  /// { "topic": "...", "champ": "temperature", "valeur": 23.5 }
  /// ou directement le payload JSON (le topic est alors celui de l'unique abonnement).
  /// </summary>
  public static ApiWebSocketMessage ParseWebSocketMessage(string raw)
  {
    if (string.IsNullOrEmpty(raw))
      return null;

    JToken token;
    try
    {
      token = JToken.Parse(raw);
    }
    catch
    {
      return new ApiWebSocketMessage { Payload = new JValue(raw) };
    }

    JObject obj = token as JObject;
    if (obj == null)
      return new ApiWebSocketMessage { Payload = token };

    string topic = ReadString(obj, TopicProperty);
    string field = ReadString(obj, FieldParameter) ?? ReadString(obj, "field");

    string payloadKey = FindFirstProperty(obj, PayloadKeys);
    if (payloadKey != null)
    {
      return new ApiWebSocketMessage
      {
        Topic = topic,
        Field = field,
        Payload = obj[payloadKey]
      };
    }

    if (!string.IsNullOrEmpty(field))
    {
      return new ApiWebSocketMessage
      {
        Topic = topic,
        Field = field,
        Payload = ExtractFieldValue(obj, field),
        IsFieldUpdate = true
      };
    }

    if (!string.IsNullOrEmpty(topic))
    {
      JObject payload = (JObject)obj.DeepClone();
      payload.Remove(TopicProperty);
      return new ApiWebSocketMessage { Topic = topic, Payload = payload };
    }

    return new ApiWebSocketMessage { Payload = obj };
  }

  public static byte[] SerializePayload(JToken payload)
  {
    if (payload == null)
      return Array.Empty<byte>();

    if (payload.Type == JTokenType.String)
      return Encoding.UTF8.GetBytes(payload.Value<string>() ?? string.Empty);

    return Encoding.UTF8.GetBytes(payload.ToString(Formatting.None));
  }

  //-------------Lecture des réponses HTTP-------------

  /// <summary>
  /// Extrait la valeur d'un champ depuis la réponse de /api/derniere.
  /// Gère une valeur brute, un objet déjà au format du message MQTT, ou un
  /// objet enveloppé ({"valeur": ...}, {"data": ...}, ...).
  /// </summary>
  public static JToken ExtractFieldValue(JToken response, string field)
  {
    field = AdaptField(field);
    return ExtractFieldValue(response, field, 0);
  }

  private static JToken ExtractFieldValue(JToken response, string field, int depth)
  {
    if (response == null)
      return JValue.CreateNull();

    if (response is JArray array)
    {
      if (array.Count == 0)
        return JValue.CreateNull();

      // "derniere" : si la réponse est un historique, on prend le dernier élément.
      return ExtractFieldValue(array[array.Count - 1], field, depth + 1);
    }

    JObject obj = response as JObject;
    if (obj != null)
    {
      if (!string.IsNullOrEmpty(field))
      {
        if (TryGetPath(obj, field, out JToken pathValue))
          return pathValue;

        string lastSegment = LastSegment(field);
        if (obj.TryGetValue(lastSegment, out JToken namedValue))
          return namedValue;

        if (obj.TryGetValue(field, out JToken exactValue))
          return exactValue;
      }

      if (depth < 3)
      {
        foreach (string key in ValueWrapperKeys)
        {
          if (obj.TryGetValue(key, out JToken wrapped) && wrapped != null)
            return ExtractFieldValue(wrapped, field, depth + 1);
        }

        if (obj.Count == 1)
        {
          foreach (JProperty property in obj.Properties())
            return ExtractFieldValue(property.Value, field, depth + 1);
        }
      }
    }

    return response;
  }

  public static bool TryGetPath(JObject obj, string path, out JToken value)
  {
    value = null;
    if (obj == null || string.IsNullOrEmpty(path))
      return false;

    string[] parts = path.Split('.');
    JToken current = obj;

    foreach (string part in parts)
    {
      JObject currentObject = current as JObject;
      if (currentObject == null || !currentObject.TryGetValue(part, out JToken next))
        return false;

      current = next;
    }

    value = current;
    return true;
  }

  /// <summary>
  /// Place une valeur dans un objet JSON en suivant un chemin pointé
  /// (ex: "buse.temp" => { "buse": { "temp": ... } }), comme le format MQTT.
  /// </summary>
  public static void SetFieldValue(JObject target, string field, JToken value)
  {
    if (target == null || string.IsNullOrEmpty(field))
      return;

    string[] parts = field.Split('.');
    JObject current = target;

    for (int i = 0; i < parts.Length - 1; i++)
    {
      JObject next = current[parts[i]] as JObject;
      if (next == null)
      {
        next = new JObject();
        current[parts[i]] = next;
      }
      current = next;
    }

    current[parts[parts.Length - 1]] = value != null ? value.DeepClone() : JValue.CreateNull();
  }

  public static JObject BuildPayload(IDictionary<string, JToken> fieldValues)
  {
    JObject payload = new JObject();
    if (fieldValues == null)
      return payload;

    foreach (KeyValuePair<string, JToken> entry in fieldValues)
      SetFieldValue(payload, entry.Key, entry.Value);

    return payload;
  }

  private static string LastSegment(string path)
  {
    int index = path.LastIndexOf('.');
    return index >= 0 ? path.Substring(index + 1) : path;
  }

  private static string ReadString(JObject obj, string key)
  {
    if (obj.TryGetValue(key, out JToken token) && token != null && token.Type == JTokenType.String)
      return token.Value<string>();

    return null;
  }

  private static string FindFirstProperty(JObject obj, string[] keys)
  {
    foreach (string key in keys)
    {
      if (obj.TryGetValue(key, out JToken token) && token != null)
        return key;
    }

    return null;
  }
}
