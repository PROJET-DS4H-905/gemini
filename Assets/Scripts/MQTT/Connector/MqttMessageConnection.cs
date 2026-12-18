using System;

/// <summary>
/// Adapte l'implémentation MQTT existante (IMqttConnection) à IMessageConnection.
/// Le code MQTT lui-même n'est pas modifié : ce wrapper se contente de déléguer.
/// </summary>
public class MqttMessageConnection : IMessageConnection
{
  private readonly IMqttConnection inner;
  private MqttSecrets secrets;

  public MqttMessageConnection(IMqttConnection inner)
  {
    this.inner = inner ?? throw new ArgumentNullException(nameof(inner));

    inner.Connected += HandleConnected;
    inner.Disconnected += HandleDisconnected;
    inner.MessageReceived += HandleMessageReceived;
    inner.Error += HandleError;
  }

  public bool IsConnected => inner.IsConnected;

  public event Action Connected;
  public event Action Disconnected;
  public event Action<string, byte[]> MessageReceived;
  public event Action<string> Error;

  public void SetSecrets(MqttSecrets mqttSecrets)
  {
    secrets = mqttSecrets;
  }

  public void Connect()
  {
    if (secrets == null)
    {
      Error?.Invoke("Identifiants MQTT non chargés.");
      return;
    }

    inner.Connect(secrets);
  }

  public void Subscribe(string topic, string[] fields = null)
  {
    // MQTT s'abonne au topic entier : les champs ne concernent que l'API.
    inner.Subscribe(topic, MqttQosLevel.AtMostOnce);
  }

  public void Unsubscribe(string topic)
  {
    inner.Unsubscribe(topic);
  }

  public void Disconnect()
  {
    inner.Connected -= HandleConnected;
    inner.Disconnected -= HandleDisconnected;
    inner.MessageReceived -= HandleMessageReceived;
    inner.Error -= HandleError;

    inner.Disconnect();
  }

  private void HandleConnected() => Connected?.Invoke();

  private void HandleDisconnected() => Disconnected?.Invoke();

  private void HandleMessageReceived(string topic, byte[] payload)
  {
    MessageReceived?.Invoke(topic, payload);
  }

  private void HandleError(string message) => Error?.Invoke(message);
}
