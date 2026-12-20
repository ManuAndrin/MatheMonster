using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Isolated browser WebSocket transport probe. This deliberately does not
/// create a match or touch the existing desktop multiplayer client.
/// </summary>
public sealed class BrowserWebSocketProbe : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void MMWebSocketConnect(string gameObjectName, string url);

    [DllImport("__Internal")]
    private static extern void MMWebSocketSend(string gameObjectName, string message);

    [DllImport("__Internal")]
    private static extern void MMWebSocketClose(string gameObjectName);
#endif

    private string _serverUrl = "ws://127.0.0.1:5080/ws";
    private string _status = "Not connected.";
    private string _lastResponse = "";
    private bool _connecting;
    private bool _connected;
    private Rect _window = new Rect(12f, 12f, 430f, 270f);

    private void OnGUI()
    {
        _window = GUI.Window(92818, _window, DrawWindow, "MatheMonster Browser Network Test");
    }

    private void DrawWindow(int windowId)
    {
        GUILayout.BeginVertical();
        GUILayout.Label("Server WebSocket URL");
        GUI.enabled = !_connecting && !_connected;
        _serverUrl = GUILayout.TextField(_serverUrl);
        GUI.enabled = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        if (!_connected && !_connecting)
        {
            if (GUILayout.Button("Test Browser Connection"))
                Connect();
        }
        else if (_connected)
        {
            if (GUILayout.Button("Disconnect"))
                Disconnect();
        }
#else
        GUI.enabled = false;
        GUILayout.Button("Available in a WebGL build");
        GUI.enabled = true;
#endif

        GUILayout.Space(6f);
        GUILayout.Label("Status: " + _status);
        GUILayout.Label("Server response:");
        GUILayout.TextArea(string.IsNullOrEmpty(_lastResponse) ? "(waiting for response)" : _lastResponse,
            GUILayout.Height(76f));
        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
    }

    private void Connect()
    {
        if (_connecting || _connected) return;

        if (!Uri.TryCreate(_serverUrl.Trim(), UriKind.Absolute, out Uri endpoint) ||
            (endpoint.Scheme != "ws" && endpoint.Scheme != "wss"))
        {
            _status = "Enter a valid ws:// or wss:// URL.";
            return;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        _lastResponse = "";
        _connecting = true;
        _status = "Opening browser WebSocket...";
        MMWebSocketConnect(gameObject.name, endpoint.ToString());
#else
        _status = "This probe requires a WebGL player build.";
#endif
    }

    private void Disconnect()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebSocketClose(gameObject.name);
#endif
        _connecting = false;
        _connected = false;
        _status = "Disconnected.";
    }

    // Called by the .jslib browser WebSocket callbacks.
    public void OnBrowserWebSocketOpen(string unused)
    {
        _connecting = false;
        _connected = true;
        _status = "Socket opened. Sending a harmless protocol probe...";

#if UNITY_WEBGL && !UNITY_EDITOR
        // This intentionally asks for no match action. The server should reply
        // with its normal "Create or join a match first" protocol error.
        MMWebSocketSend(gameObject.name,
            "{\"protocolVersion\":" + MatheMonster.Multiplayer.GameProtocol.CurrentVersion +
            ",\"type\":\"browser-transport-probe\"}");
#endif
    }

    public void OnBrowserWebSocketMessage(string message)
    {
        _lastResponse = message;
        _status = "Received a response from the MatheMonster server.";
    }

    public void OnBrowserWebSocketError(string detail)
    {
        _connecting = false;
        _connected = false;
        _status = "Browser WebSocket error: " + detail;
    }

    public void OnBrowserWebSocketClose(string detail)
    {
        _connecting = false;
        _connected = false;
        if (!string.IsNullOrEmpty(detail))
            _status = "Socket closed: " + detail;
        else if (_status != "Disconnected.")
            _status = "Socket closed.";
    }

    private void OnDestroy()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebSocketClose(gameObject.name);
#endif
    }
}
