using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;

[System.Serializable]
public class MqttSecrets
{
    private const int RequestTimeoutSeconds = 5;

    public string broker;
    public int port;

    public bool useTls;

    public string username;
    public string password;

    // Optional full WebSocket URL, used only by the WebGL implementation.
    public string websocketUrl;

    public static IEnumerator LoadAsync(string url, Action<MqttSecrets> onLoaded)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            Debug.LogError("MQTT credentials URL is empty.");
            onLoaded?.Invoke(null);
            yield break;
        }

        string trimmedUrl = url.Trim();

        using (UnityWebRequest request = UnityWebRequest.Get(trimmedUrl))
        {
            request.timeout = RequestTimeoutSeconds;

            UnityWebRequestAsyncOperation operation;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (Exception ex)
            {
                Debug.LogError($"Unable to request MQTT credentials from {trimmedUrl}: {ex.Message}");
                onLoaded?.Invoke(null);
                yield break;
            }

            yield return operation;

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"Unable to load MQTT credentials from {trimmedUrl}: {request.error}");
                onLoaded?.Invoke(null);
                yield break;
            }

            MqttSecrets secrets = Parse(request.downloadHandler.text, trimmedUrl);

            if (secrets != null &&
                string.IsNullOrEmpty(secrets.broker) &&
                string.IsNullOrEmpty(secrets.websocketUrl))
            {
                Debug.LogError($"MQTT credentials from {trimmedUrl} contain no broker or websocketUrl.");
                secrets = null;
            }

            onLoaded?.Invoke(secrets);
        }
    }

    private static MqttSecrets Parse(string json, string location)
    {
        try
        {
            MqttSecrets secrets = JsonConvert.DeserializeObject<MqttSecrets>(json);
            if (secrets == null)
                Debug.LogError($"MQTT credentials at {location} are empty.");

            return secrets;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Unable to parse MQTT credentials at {location}: {ex.Message}");
            return null;
        }
    }
}
