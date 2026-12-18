/// <summary>
/// Transport utilisé par le Connector pour recevoir les messages.
/// </summary>
public enum ConnectionMode
{
  /// <summary>Broker MQTT (implémentation existante, conservée).</summary>
  Mqtt = 0,

  /// <summary>API HTTP : polling GET /api/derniere toutes les secondes.</summary>
  ApiHttp = 1,

  /// <summary>API WebSocket : handshake puis réception des messages poussés.</summary>
  ApiWebSocket = 2
}
