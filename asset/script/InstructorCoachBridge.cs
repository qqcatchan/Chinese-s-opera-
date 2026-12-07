using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public class InstructorCommandPayload
{
    public string type;
    public string targetScene;
    public string module;
    public string[] segmentIds;
    public int targetAngle;
    public string interactionMode;
    public string speechText;
}

/// <summary>
/// Receives instructor commands over loopback HTTP and dispatches them to the
/// configured trainer components on Unity's main thread.
/// </summary>
public class InstructorCoachBridge : MonoBehaviour
{
    public static InstructorCoachBridge Instance { get; private set; }

    [Header("Local HTTP listener")]
    public int listenPort = 8765;
    public bool autoStartListener = true;
    [Tooltip("Exact browser origins allowed to send commands, e.g. http://localhost:3000. Add the actual UI origin here.")]
    public List<string> allowedOrigins = new List<string>();

    [Header("Optional command receivers (must implement the named methods below)")]
    public MonoBehaviour sceneController;
    public MonoBehaviour trainingManager;

    private const int MaxRequestBytes = 65536;
    private const string SceneRouteMethod = "HandleInstructorCommandRouting";
    private const string TrainingRouteMethod = "ExecuteInstructorModuleCommand";

    private HttpListener httpListener;
    private Thread listenerThread;
    private volatile bool isRunning;
    private readonly ConcurrentQueue<InstructorCommandPayload> commandQueue =
        new ConcurrentQueue<InstructorCommandPayload>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (autoStartListener)
            StartServer();
    }

    public void StartServer()
    {
        if (isRunning)
            return;

        try
        {
            httpListener = new HttpListener();
            httpListener.Prefixes.Add("http://127.0.0.1:" + listenPort + "/");
            httpListener.Start();
            isRunning = true;
            listenerThread = new Thread(ListenLoop) { IsBackground = true };
            listenerThread.Start();
            Debug.Log("[InstructorCoachBridge] Listening on http://127.0.0.1:" + listenPort + "/");
        }
        catch (Exception ex)
        {
            isRunning = false;
            Debug.LogError("[InstructorCoachBridge] Could not start listener: " + ex.Message);
            StopServer();
        }
    }

    private void ListenLoop()
    {
        while (isRunning && httpListener != null && httpListener.IsListening)
        {
            HttpListenerContext context = null;
            try
            {
                context = httpListener.GetContext();
                HandleRequest(context);
            }
            catch (Exception ex)
            {
                if (isRunning)
                    Debug.LogWarning("[InstructorCoachBridge] Request failed: " + ex.Message);
                if (context != null)
                    CloseResponse(context.Response);
            }
        }
    }

    private void HandleRequest(HttpListenerContext context)
    {
        HttpListenerRequest request = context.Request;
        HttpListenerResponse response = context.Response;
        string origin = request.Headers["Origin"];

        // Browser clients must be explicitly trusted in allowedOrigins.
        if (!string.IsNullOrEmpty(origin))
        {
            if (!IsAllowedOrigin(origin))
            {
                WriteResponse(response, 403, "{\"status\":\"forbidden\"}", null);
                return;
            }

            response.AddHeader("Access-Control-Allow-Origin", origin);
            response.AddHeader("Vary", "Origin");
            response.AddHeader("Access-Control-Allow-Methods", "POST, OPTIONS");
            response.AddHeader("Access-Control-Allow-Headers", "Content-Type");
        }

        if (request.HttpMethod == "OPTIONS")
        {
            WriteResponse(response, 204, "", origin);
            return;
        }

        if (request.HttpMethod != "POST")
        {
            WriteResponse(response, 405, "{\"status\":\"method_not_allowed\"}", origin);
            return;
        }

        if (request.ContentLength64 > MaxRequestBytes)
        {
            WriteResponse(response, 413, "{\"status\":\"payload_too_large\"}", origin);
            return;
        }

        string body;
        using (StreamReader reader = new StreamReader(request.InputStream, request.ContentEncoding ?? Encoding.UTF8))
        {
            char[] buffer = new char[4096];
            StringBuilder builder = new StringBuilder();
            int count;
            while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                builder.Append(buffer, 0, count);
                if (builder.Length > MaxRequestBytes)
                {
                    WriteResponse(response, 413, "{\"status\":\"payload_too_large\"}", origin);
                    return;
                }
            }
            body = builder.ToString();
        }

        InstructorCommandPayload payload;
        try
        {
            payload = JsonUtility.FromJson<InstructorCommandPayload>(body);
        }
        catch (Exception)
        {
            payload = null;
        }

        if (payload == null || string.IsNullOrWhiteSpace(payload.type))
        {
            WriteResponse(response, 400, "{\"status\":\"invalid_command\"}", origin);
            return;
        }

        commandQueue.Enqueue(payload);
        WriteResponse(response, 200, "{\"status\":\"ok\",\"role\":\"Instructor\"}", origin);
    }

    private bool IsAllowedOrigin(string origin)
    {
        if (allowedOrigins == null)
            return false;

        for (int i = 0; i < allowedOrigins.Count; i++)
        {
            if (string.Equals(allowedOrigins[i], origin, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static void WriteResponse(HttpListenerResponse response, int statusCode, string body, string origin)
    {
        try
        {
            response.StatusCode = statusCode;
            if (!string.IsNullOrEmpty(origin))
            {
                response.AddHeader("Access-Control-Allow-Origin", origin);
                response.AddHeader("Vary", "Origin");
            }
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? "");
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            if (bytes.Length > 0)
                response.OutputStream.Write(bytes, 0, bytes.Length);
            response.Close();
        }
        catch (Exception)
        {
            CloseResponse(response);
        }
    }

    private static void CloseResponse(HttpListenerResponse response)
    {
        try { response.Close(); }
        catch (Exception) { }
    }

    private void Update()
    {
        InstructorCommandPayload command;
        while (commandQueue.TryDequeue(out command))
            RouteCommand(command);
    }

    private void RouteCommand(InstructorCommandPayload command)
    {
        if (sceneController != null)
        {
            sceneController.SendMessage(SceneRouteMethod, command, SendMessageOptions.DontRequireReceiver);
            return;
        }

        if (trainingManager != null)
        {
            trainingManager.SendMessage(TrainingRouteMethod, command, SendMessageOptions.DontRequireReceiver);
            return;
        }

        Debug.LogWarning("[InstructorCoachBridge] Assign a sceneController or trainingManager that implements the matching command method.");
    }

    public void StopServer()
    {
        isRunning = false;
        try
        {
            if (httpListener != null)
            {
                if (httpListener.IsListening)
                    httpListener.Stop();
                httpListener.Close();
                httpListener = null;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[InstructorCoachBridge] Error while stopping listener: " + ex.Message);
        }
    }

    private void OnDestroy()
    {
        StopServer();
        if (Instance == this)
            Instance = null;
    }
}
