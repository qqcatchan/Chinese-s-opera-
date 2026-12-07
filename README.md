# 🎭 Chinese Opera Training System | 中文戲曲訓練系統

A cross-platform Chinese opera training prototype combining Unity/C# samples, a browser-based pose demo, and real-time signaling experiments.

一個跨平台中文戲曲訓練原型，包含 Unity／C# 示範、瀏覽器姿勢偵測，以及即時通訊實驗。

> **Project status / 專案狀態:** This repository contains prototypes and planning material, not yet a complete, ready-to-open Unity project. The scripts and architecture below describe current samples and proposed next steps; verify each file and scene before relying on it in production.
>
> 本倉庫包含原型和規劃文件，尚未整理成可直接開啟的完整 Unity 專案。下文會區分現有示範與建議架構；正式使用前請先核對程式及場景。

## What is in this repository | 專案內容

- **Unity C# sample:** [`Ai instructor training.cs`](./Ai%20instructor%20training.cs) defines `AIImmersiveTrainer` with sample role, music, scene-object, and module controls.
- **GitHub Pages pose demo:** [`docs/index.html`](./docs/index.html) uses MediaPipe Pose and browser camera/microphone APIs.
- **Bilingual Instructor command page:** [`docs/instructor.html`](./docs/instructor.html) provides a configurable command form for a locally running Unity listener.
- **Unity listener bridge sample:** [`asset/script/InstructorCoachBridge.cs`](./asset/script/InstructorCoachBridge.cs) receives local HTTP commands and connects supported commands to the existing `AIImmersiveTrainer` sample.
- **Mobile frontend:** [`frontend/mobile-demo/`](./frontend/mobile-demo/).
- **Signaling prototype:** [`backend/signaling/`](./backend/signaling/).
- **Sample Unity scene files:** [`asset/scene/`](./asset/scene/).

## Instructor command demo | Instructor 指令示範

Open the [Instructor control page](./docs/instructor.html). The page lets you choose the listener URL, scene, module, segment IDs, target angle, interaction mode, and spoken prompt. The page sends a JSON `POST` to the listener; it does not start Unity or host a listener itself.

開啟 [Instructor 控制頁面](./docs/instructor.html)，即可設定 Listener 網址、場景、模組、動作片段 ID、目標角度、互動模式及提示文字。網頁會傳送 JSON `POST` 指令；它不會自行啟動 Unity 或建立 Listener。

### Important limits | 重要限制

- Run the C# bridge inside the Unity project on the **same computer** as the browser. Add it to a GameObject and assign/configure its scene allow-list.
- The current `AIImmersiveTrainer` sample can select a training module. It does **not** contain the animation-segment, target-angle, speech synthesis, or interactive-resume APIs described by the command format. The bridge exposes the complete command through an event so those features can be connected to real project components; it does not pretend those features are already implemented.
- A GitHub Pages site is HTTPS, while the default Unity listener is local HTTP. Browsers may block HTTPS-to-HTTP requests (mixed content/private-network protections). If that happens, use a local development copy served from `localhost`, or implement a properly secured HTTPS/WebSocket relay. Do not expose an unauthenticated listener to the public network.
- Camera/microphone access requires browser permission and a secure context (HTTPS or localhost).

- 請在與瀏覽器**同一部電腦**的 Unity 專案中執行 C# Bridge，並把它加到 GameObject；場景允許清單亦要按實際 Build Settings 設定。
- 目前的 `AIImmersiveTrainer` 示範只支援選擇訓練模組，**尚未**提供動作片段、目標角度、語音合成或互動續播 API。Bridge 會透過事件提供完整指令，方便接上實際元件；不會假裝尚未存在的功能已經完成。
- GitHub Pages 使用 HTTPS，而預設 Unity Listener 使用本機 HTTP。瀏覽器可能因混合內容／私有網路安全限制而阻擋連線。若遇到問題，請使用由 `localhost` 提供的本機網頁，或另行建立有適當安全保護的 HTTPS／WebSocket 中繼服務。切勿把未驗證的 Listener 公開到網際網路。
- 相機／麥克風需要瀏覽器權限，並須在安全來源（HTTPS 或 localhost）下使用。

## Proposed Unity architecture | 建議 Unity 架構

The following layout is a **proposal**, not a claim that every file already exists:

以下目錄是**建議規劃**，不代表所有檔案已經存在：

```text
vr-opera-training/
├── Assets/
│   ├── Scripts/
│   │   ├── PlatformSelector.cs       # Platform selection / 平台選擇
│   │   ├── OperaTrainingManager.cs   # Training flow / 訓練流程
│   │   ├── TrainingEvaluator.cs      # Scoring / 評分
│   │   ├── ReportGenerator.cs        # JSON reports / JSON 報告
│   │   ├── SceneController.cs        # Scene navigation / 場景切換
│   │   ├── OperaManager.cs           # Global coordinator / 全域主控
│   │   └── OperaData.cs              # Track data / 曲目資料
│   ├── Scenes/                       # MainMenu, VR, Projector, Mobile, Web, stages
│   ├── Resources/  Animations/  Audio/  Prefabs/  Images/  Reports/
├── Data/
│   └── operaTracks.json
└── README.md
```

| Script / 腳本 | Responsibility / 職責 |
|---|---|
| `PlatformSelector.cs` | Select VR, Projector, Mobile, or Web and route to a scene. / 選擇 VR、投影、手機或網頁平台並切換場景。 |
| `OperaData.cs` | Read and query track and training-step data. / 讀取及查詢曲目和訓練步驟資料。 |
| `OperaTrainingManager.cs` | Coordinate training steps and demonstration audio. / 協調訓練步驟及示範音訊。 |
| `TrainingEvaluator.cs` | Collect score samples and calculate evaluation results. / 收集分數樣本並計算評估結果。 |
| `ReportGenerator.cs` | Export evaluation history as JSON. / 將評估紀錄匯出為 JSON。 |
| `SceneController.cs` | Encapsulate scene loading and navigation. / 封裝場景載入和導覽。 |
| `OperaManager.cs` | Coordinate application-wide setup and services. / 協調全域初始化及服務。 |

## Sample track data | 曲目資料範例

```json
{
  "tracks": [
    {
      "trackId": "track_01",
      "title": "帝女花 · 香夭",
      "roleType": "子喉 / 平喉",
      "stageName": "Stage1",
      "audioFileName": "xiang_yao_demo.wav",
      "targetScore": 80.0,
      "notes": "注意起拍節奏與尾音收腔"
    }
  ]
}
```

This is an example schema. A Unity data loader and platform-specific asset paths still need to be implemented and tested.

以上只是資料格式範例；仍需實作 Unity 資料載入器，並測試各平台的資源路徑。

## Running and deployment | 執行與部署

1. For the browser pose demo, grant camera/microphone permissions and serve the page from HTTPS or `localhost`.
2. Before Unity scene transitions, add the actual scene assets to **Build Settings → Scenes In Build**.
3. For mobile/WebGL, avoid assuming arbitrary filesystem paths; test `StreamingAssets`, `Resources`, or another platform-supported delivery method.
4. Check the repository's **Settings → Pages** and Actions status for the current publishing configuration.

1. 使用瀏覽器姿勢示範時，請授予相機／麥克風權限，並以 HTTPS 或 `localhost` 提供網頁。
2. Unity 場景切換前，請把實際場景加入 **Build Settings → Scenes In Build**。
3. 手機／WebGL 不應假設可使用任意檔案路徑；請測試 `StreamingAssets`、`Resources` 或其他平台支援方式。
4. 請在倉庫 **Settings → Pages** 及 Actions 頁面確認目前發布設定與工作流程狀態。

## Historical architecture notes | 架構背景備註

Earlier planning referred to issues #1, #2/#3, and #5 in the related `chanqueenieolivia-ui/Chinese-s-opera-` repository. Those references are historical planning context, not a guarantee that the same issues or implementation are present in this repository.

早期規劃曾參考相關倉庫 `chanqueenieolivia-ui/Chinese-s-opera-` 的 Issue #1、#2／#3 及 #5。這些是背景規劃資料，不代表本倉庫一定有相同 Issue 或已完成相應實作。
