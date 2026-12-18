using System;

/// <summary>
/// Transport bas niveau utilisé par WebSocketApiConnection.
/// Deux implémentations : ClientWebSocket (natif/Editor) et WebSocket JS (WebGL).
/// </summary>
internal interface IApiWebSocketTransport
{
  event Action Opened;
  event Action<string> MessageReceived;
  event Action<string> Error;
  event Action Closed;

  void Connect(string url);

  void Send(string text);

  void Close();
}
