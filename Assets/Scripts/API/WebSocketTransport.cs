#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal sealed class ClientWebSocketTransport : IApiWebSocketTransport
{
  private const int ReceiveBufferSize = 8192;

  private readonly SynchronizationContext syncContext;
  private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
  private readonly object gate = new object();

  private ClientWebSocket socket;
  private CancellationTokenSource cancellation;
  private int generation;

  public ClientWebSocketTransport()
  {
    // Créé sur le main thread : permet de renvoyer les callbacks sur le main thread.
    syncContext = SynchronizationContext.Current;
  }

  public event Action Opened;
  public event Action<string> MessageReceived;
  public event Action<string> Error;
  public event Action Closed;

  public void Connect(string url)
  {
    CloseInternal();

    ClientWebSocket newSocket = new ClientWebSocket();
    CancellationTokenSource newCancellation = new CancellationTokenSource();

    int newGeneration;
    lock (gate)
    {
      socket = newSocket;
      cancellation = newCancellation;
      generation++;
      newGeneration = generation;
    }

    _ = ConnectAndReceiveAsync(newSocket, newCancellation.Token, newGeneration, url);
  }

  private async Task ConnectAndReceiveAsync(ClientWebSocket ws, CancellationToken token, int gen, string url)
  {
    try
    {
      await ws.ConnectAsync(new Uri(url), token).ConfigureAwait(false);

      if (!IsCurrent(gen))
        return;

      Post(() =>
      {
        if (IsCurrent(gen))
          Opened?.Invoke();
      });

      using (MemoryStream messageBuffer = new MemoryStream())
      {
        byte[] buffer = new byte[ReceiveBufferSize];

        while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
        {
          messageBuffer.SetLength(0);

          WebSocketReceiveResult result;
          do
          {
            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);

            if (result.MessageType == WebSocketMessageType.Close)
            {
              Post(() =>
              {
                if (IsCurrent(gen))
                  Closed?.Invoke();
              });
              return;
            }

            messageBuffer.Write(buffer, 0, result.Count);
          } while (!result.EndOfMessage);

          string message = Encoding.UTF8.GetString(messageBuffer.ToArray());
          Post(() =>
          {
            if (IsCurrent(gen))
              MessageReceived?.Invoke(message);
          });
        }
      }
    }
    catch (OperationCanceledException)
    {
    }
    catch (ObjectDisposedException)
    {
    }
    catch (Exception ex)
    {
      Post(() =>
      {
        if (!IsCurrent(gen))
          return;

        Error?.Invoke(ex.Message);
        Closed?.Invoke();
      });
    }
  }

  public void Send(string text)
  {
    ClientWebSocket ws;
    int gen;

    lock (gate)
    {
      ws = socket;
      gen = generation;
    }

    if (ws == null || ws.State != WebSocketState.Open)
      return;

    _ = SendAsync(ws, text ?? string.Empty, gen);
  }

  private async Task SendAsync(ClientWebSocket ws, string text, int gen)
  {
    byte[] bytes = Encoding.UTF8.GetBytes(text);

    await sendLock.WaitAsync().ConfigureAwait(false);
    try
    {
      if (ws.State == WebSocketState.Open)
      {
        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None)
          .ConfigureAwait(false);
      }
    }
    catch (Exception ex)
    {
      Post(() =>
      {
        if (IsCurrent(gen))
          Error?.Invoke(ex.Message);
      });
    }
    finally
    {
      sendLock.Release();
    }
  }

  public void Close()
  {
    CloseInternal();
  }

  private void CloseInternal()
  {
    ClientWebSocket oldSocket;
    CancellationTokenSource oldCancellation;

    lock (gate)
    {
      generation++;
      oldSocket = socket;
      oldCancellation = cancellation;
      socket = null;
      cancellation = null;
    }

    try
    {
      oldCancellation?.Cancel();
    }
    catch (ObjectDisposedException)
    {
    }

    try
    {
      oldSocket?.Dispose();
    }
    catch (ObjectDisposedException)
    {
    }

    try
    {
      oldCancellation?.Dispose();
    }
    catch (ObjectDisposedException)
    {
    }
  }

  private bool IsCurrent(int gen)
  {
    lock (gate)
      return gen == generation;
  }

  private void Post(Action action)
  {
    if (action == null)
      return;

    if (syncContext != null)
      syncContext.Post(_ => action(), null);
    else
      action();
  }
}
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Scripting;

[System.Serializable, Preserve]
public class ApiWebSocketJsEvent
{
  public string type;
  public string data;
  public string message;
}

[Preserve]
public class ApiWebSocketJsBridge : MonoBehaviour
{
  internal JsWebSocketTransport Owner;

  [Preserve]
  public void OnApiWebSocketJsEvent(string json)
  {
    if (Owner != null)
      Owner.HandleEvent(json);
  }
}

internal sealed class JsWebSocketTransport : IApiWebSocketTransport
{
  [DllImport("__Internal")]
  private static extern void ApiWebSocket_Connect(int id, string target, string url);

  [DllImport("__Internal")]
  private static extern void ApiWebSocket_Send(int id, string text);

  [DllImport("__Internal")]
  private static extern void ApiWebSocket_Close(int id);

  private static int nextId = 1;

  private readonly int id = nextId++;
  private ApiWebSocketJsBridge bridge;

  public event Action Opened;
  public event Action<string> MessageReceived;
  public event Action<string> Error;
  public event Action Closed;

  public void Connect(string url)
  {
    Close();

    GameObject bridgeObject = new GameObject("ApiWebSocketJsBridge_" + id);
    bridge = bridgeObject.AddComponent<ApiWebSocketJsBridge>();
    bridge.Owner = this;

    try
    {
      ApiWebSocket_Connect(id, bridge.gameObject.name, url);
    }
    catch (Exception ex)
    {
      Error?.Invoke(ex.Message);
    }
  }

  public void Send(string text)
  {
    if (bridge == null)
      return;

    try
    {
      ApiWebSocket_Send(id, text ?? string.Empty);
    }
    catch (Exception ex)
    {
      Error?.Invoke(ex.Message);
    }
  }

  public void Close()
  {
    if (bridge == null)
      return;

    ApiWebSocketJsBridge bridgeToDestroy = bridge;
    bridge = null;

    try
    {
      ApiWebSocket_Close(id);
    }
    catch (Exception ex)
    {
      Debug.LogWarning("Erreur lors de la fermeture WebSocket : " + ex.Message);
    }

    if (bridgeToDestroy != null)
      UnityEngine.Object.Destroy(bridgeToDestroy.gameObject);
  }

  public void HandleEvent(string json)
  {
    ApiWebSocketJsEvent evt;
    try
    {
      evt = JsonConvert.DeserializeObject<ApiWebSocketJsEvent>(json);
    }
    catch (Exception ex)
    {
      Debug.LogWarning("Événement WebSocket illisible : " + ex.Message);
      return;
    }

    if (evt == null || string.IsNullOrEmpty(evt.type))
      return;

    switch (evt.type)
    {
      case "open":
        Opened?.Invoke();
        break;

      case "message":
        MessageReceived?.Invoke(evt.data ?? string.Empty);
        break;

      case "error":
        Error?.Invoke(evt.message ?? "Erreur WebSocket");
        break;

      case "close":
        Closed?.Invoke();
        break;
    }
  }
}
#endif
