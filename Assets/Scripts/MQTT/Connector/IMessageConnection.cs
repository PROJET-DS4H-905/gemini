using System;

/// <summary>
/// Abstraction d'une source de messages (MQTT, API HTTP, API WebSocket).
/// Le Subscriber ne dépend que de cette interface : changer de transport
/// ne change pas son comportement.
/// </summary>
public interface IMessageConnection
{
  bool IsConnected { get; }

  event Action Connected;
  event Action Disconnected;
  event Action<string, byte[]> MessageReceived;
  event Action<string> Error;

  /// <summary>Démarre la connexion (ou la relance si elle a été perdue).</summary>
  void Connect();

  /// <summary>
  /// S'abonne à un topic.
  /// <paramref name="fields"/> contient les champs désirés (utilisés par l'API
  /// pour le paramètre "champ"). L'implémentation MQTT l'ignore.
  /// </summary>
  void Subscribe(string topic, string[] fields = null);

  void Unsubscribe(string topic);

  void Disconnect();
}
