using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Local-only HTTP bridge for the bilingual Instructor web demo.
/// 本機限定 HTTP Bridge，供中英文 Instructor 網頁示範使用。
/// Add this component to a persistent GameObject in the Unity scene.
/// </summary>
public sealed class InstructorCoachBridge : MonoBehaviour
{
    [Serializable]
    public sealed class InstructorCommandPayload
    {
        public string type;
        public string targetScene;
        public string module;
        public string[] segmentIds;
        public int targetAngle;
        public string interactionMode;
        public string speechText;
    }

    [Serializable]
    private sealed class BridgeResponse
    {
        public string status;
        public string role;
        public string error;

        public BridgeResponse(string status, string role, string error = null)
        {
            this.status = status;
            this.role = role;
            this.error = error;
        }
    }

    [Header("Local listener / 本機監聽器")]
    [SerializeField] private int listenPort = 8765;
    [SerializeField] private bool startOnAwake = true;

    [Header("Allowed scene names from Build Settings / 允許載入的場景名稱")]
    [SerializeField] private string[] allowedSceneNames = { "Stage1", "Stage2", "WebScene", "ProjectorScene", "MobileScene", "VRscenc" };

    [Header("Optional existing trainer / 選填：現有訓練控制器")]
    [SerializeField] private AIImmersiveTrainer trainer;

    /// <summary>Subscribe project-specific animation, speech and interaction handlers here.</summary>
    public event Action<InstructorCommandPayload> CommandReceived;

    private readonly ConcurrentQueue<InstructorCommandPayload> commandQueue = new ConcurrentQueue<InstructorCommandPayload>();
    private HttpListener httpListener;
    private Thread listenerThread;
    private volatile bool running;
    private InstructorCommandPayload pendingSceneCommand;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (startOnAwake) StartServer();
    }

    public void StartServer()
    {
        if (running) return;
        try
        {
            httpListener = new HttpListener();
            // Bind loopback only; do not expose this unauthenticated demo to the LAN.
            httpListener.Prefixes.Add($"http://127.0.0.1:{listenPort}/");
            httpListener.Start();
            running = true;
            listenerThread = new Thread(ListenLoop) { IsBackground = true, Name = "InstructorCoachBridge" };
            listenerThread.Start();
            Debug.Log($"[InstructorCoachBridge] Listening on http://127.0.0.1:{listenPort}/");
        }
        catch (Exception exception)
        {
            running = false;
            Debug.LogError($"[InstructorCoachBridge] Listener failed to start: {exception.Message}");
            StopServer();
        }
    }

    private void ListenLoop()
    {
        while (running && httpListener != null && httpListener.IsListening)
        {
            HttpListenerContext context = null;
            try
            {
                context = httpListener.GetContext();
                HandleRequest(context);
            }
            catch (HttpListenerException) { if (running) Debug.LogWarning("[InstructorCoachBridge] Listener request interrupted."); }
            catch (ObjectDisposedException) { break; }
            catch (Exception exception)
            {
                Debug.LogWarning($"[InstructorCoachBridge] Request failed: {exception.Message}");
                if (context != null) WriteResponse(context.Response, 500, new BridgeResponse("error", "Instructor", "Request failed"));
            }
        }
    }

    private void HandleRequest(HttpListenerContext context)
    {
        HttpListenerRequest request = context.Request;
        HttpListenerResponse response = context.Response;
        string origin = request.Headers["Origin"];
        if (!IsAllowedOrigin(origin))
        {
            WriteResponse(response, 403, new BridgeResponse("error", "Instructor", "Origin not allowed"));
            return;
        }
        if (!string.IsNullOrEmpty(origin))
        {
            response.Headers["Access-Control-Allow-Origin"] = origin;
            response.Headers["Vary"] = "Origin";
        }

        if (request.HttpMethod == "OPTIONS")
        {
            response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
            response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
            response.Headers["Access-Control-Max-Age"] = "300";
            WriteResponse(response, 204, null);
            return;
        }
        if (request.HttpMethod == "GET" && request.Url.AbsolutePath == "/health")
        {
            WriteResponse(response, 200, new BridgeResponse("ok", "Instructor"));
            return;
        }
        if (request.HttpMethod != "POST")
        {
            WriteResponse(response, 405, new BridgeResponse("error", "Instructor", "Use GET /health or POST /"));
            return;
        }
        if (request.Url.AbsolutePath != "/" || request.ContentType == null || !request.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
        {
            WriteResponse(response, 415, new BridgeResponse("error", "Instructor", "POST / with application/json"));
            return;
        }
        if (request.ContentLength64 > 16384)
        {
            WriteResponse(response, 413, new BridgeResponse("error", "Instructor", "Payload too large"));
            return;
        }

        string body;
        using (var reader = new StreamReader(request.InputStream, request.ContentEncoding)) body = reader.ReadToEnd();
        InstructorCommandPayload payload;
        try { payload = JsonUtility.FromJson<InstructorCommandPayload>(body); }
        catch (Exception)
        {
            WriteResponse(response, 400, new BridgeResponse("error", "Instructor", "Invalid JSON"));
            return;
        }
        string validationError = Validate(payload);
        if (validationError != null)
        {
            WriteResponse(response, 400, new BridgeResponse("error", "Instructor", validationError));
            return;
        }
        commandQueue.Enqueue(payload);
        WriteResponse(response, 202, new BridgeResponse("queued", "Instructor"));
    }

    private static bool IsAllowedOrigin(string origin)
    {
        if (string.IsNullOrEmpty(origin)) return true; // Non-browser local clients have no Origin header.
        return origin == "https://qqcatchan.github.io" ||
               origin == "http://localhost:8000" || origin == "http://127.0.0.1:8000" ||
               origin == "http://localhost:8080" || origin == "http://127.0.0.1:8080";
    }

    private string Validate(InstructorCommandPayload payload)
    {
        if (payload == null || payload.type != "TEACHING_COMMAND") return "Unsupported command type";
        if (payload.targetAngle < -180 || payload.targetAngle > 180) return "targetAngle must be between -180 and 180";
        if (!string.IsNullOrEmpty(payload.targetScene) && !IsAllowedScene(payload.targetScene)) return "targetScene is not in the allowed scene list";
        if (payload.module != null && payload.module.Length > 80) return "module is too long";
        if (payload.speechText != null && payload.speechText.Length > 2000) return "speechText is too long";
        if (payload.segmentIds != null && payload.segmentIds.Length > 32) return "Too many segmentIds";
        return null;
    }

    private bool IsAllowedScene(string sceneName)
    {
        if (allowedSceneNames == null) return false;
        foreach (string allowedName in allowedSceneNames)
            if (string.Equals(sceneName, allowedName, StringComparison.Ordinal)) return true;
        return false;
    }

    private void Update()
    {
        while (commandQueue.TryDequeue(out InstructorCommandPayload command)) RouteCommand(command);
    }

    private void RouteCommand(InstructorCommandPayload command)
    {
        if (!string.IsNullOrEmpty(command.targetScene) && SceneManager.GetActiveScene().name != command.targetScene)
        {
            pendingSceneCommand = command;
            SceneManager.LoadScene(command.targetScene);
            return;
        }
        DeliverToTrainer(command);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingSceneCommand == null || scene.name != pendingSceneCommand.targetScene) return;
        InstructorCommandPayload command = pendingSceneCommand;
        pendingSceneCommand = null;
        DeliverToTrainer(command);
    }

    private void DeliverToTrainer(InstructorCommandPayload command)
    {
        if (trainer == null) trainer = FindObjectOfType<AIImmersiveTrainer>();
        if (trainer != null && !string.IsNullOrWhiteSpace(command.module))
        {
            int moduleIndex = FindModuleIndex(command.module);
            if (moduleIndex >= 0) trainer.SwitchModule(moduleIndex);
            else Debug.LogWarning($"[InstructorCoachBridge] No existing training module matches '{command.module}'.");
        }
        if (CommandReceived != null) CommandReceived.Invoke(command);
        else if (command.targetAngle != 0 || (command.segmentIds != null && command.segmentIds.Length > 0) || !string.IsNullOrEmpty(command.speechText))
            Debug.Log("[InstructorCoachBridge] Command received. Connect CommandReceived to project animation/speech/interaction components to use those fields.");
    }

    private int FindModuleIndex(string module)
    {
        if (trainer == null || trainer.modules == null) return -1;
        int numericIndex;
        if (int.TryParse(module, out numericIndex))
            return numericIndex >= 0 && numericIndex < trainer.modules.Count ? numericIndex : -1;
        for (int i = 0; i < trainer.modules.Count; i++)
        {
            string name = trainer.modules[i] != null ? trainer.modules[i].moduleName : null;
            if (!string.IsNullOrEmpty(name) && name.IndexOf(module, StringComparison.OrdinalIgnoreCase) >= 0) return i;
        }
        if (module.Equals("run", StringComparison.OrdinalIgnoreCase) || module.Equals("warmup", StringComparison.OrdinalIgnoreCase) || module.Equals("cooldown", StringComparison.OrdinalIgnoreCase))
            return trainer.modules.Count > 0 ? 0 : -1;
        if (module.Equals("language", StringComparison.OrdinalIgnoreCase)) return FindModuleByChineseName("語言");
        if (module.Equals("fitness", StringComparison.OrdinalIgnoreCase)) return FindModuleByChineseName("運動");
        if (module.Equals("health", StringComparison.OrdinalIgnoreCase)) return FindModuleByChineseName("健康");
        return -1;
    }

    private int FindModuleByChineseName(string keyword)
    {
        for (int i = 0; i < trainer.modules.Count; i++)
        {
            string name = trainer.modules[i] != null ? trainer.modules[i].moduleName : null;
            if (!string.IsNullOrEmpty(name) && name.Contains(keyword)) return i;
        }
        return -1;
    }

    private static void WriteResponse(HttpListenerResponse response, int statusCode, BridgeResponse result)
    {
        try
        {
            response.StatusCode = statusCode;
            if (result == null) { response.ContentLength64 = 0; response.Close(); return; }
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(result));
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            response.OutputStream.Write(bytes, 0, bytes.Length);
            response.Close();
        }
        catch (Exception) { try { response.Close(); } catch (Exception) { } }
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StopServer();
    }

    private void OnDestroy() { StopServer(); }

    private void StopServer()
    {
        running = false;
        if (httpListener != null)
        {
            try { if (httpListener.IsListening) httpListener.Stop(); } catch (Exception) { }
            try { httpListener.Close(); } catch (Exception) { }
            httpListener = null;
        }
        if (listenerThread != null && listenerThread.IsAlive && Thread.CurrentThread != listenerThread)
        {
            try { listenerThread.Join(500); } catch (Exception) { }
        }
        listenerThread = null;
    }
}
