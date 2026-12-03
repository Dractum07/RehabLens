# RehabLens

RehabLens is an Android app for guided exercise without a supervisor. It uses the phone camera
to track your body in real time, measures joint angles, counts reps, and tells you when your form
slips.

Built with Unity 6, AR Foundation + ARCore and MediaPipe pose landmarking.

![RehabLens screens](Docs/UiRework/phone_overview_1.png)

## Features

- **Live pose tracking.** MediaPipe's 33-point pose landmarker runs on the rear AR camera or the
  front camera. A thin skeleton is drawn over the camera image, green when your form is good and red
  when it isn't.
- **Ten exercises.** Squats, lunges, push-ups, plank, sit-ups, bicep curls, shoulder press, jumping
  jacks, high knees and mountain climbers.
- **Getting ready.** Before a set starts, the app checks the lighting, how far away you are, how much
  of your body is visible and which way you face. It then counts down 3-2-1.
- **Rep counting and form checks.** Each rep must reach its full range of movement to count. Form
  faults (hip sag, knees past toes, and so on) must last a moment before they are flagged, so brief
  wobbles don't trigger them. A plank's timer runs only while your form is good.
- **Feedback.** A sound, a red banner, a spoken cue and a vibration when a fault appears, and a
  chime when you correct it. Each cue has a cooldown so it doesn't repeat constantly.
- **Session history.** Stored on the device in SQLite. Shows per-rep detail, trend charts and fault
  counts. Exports `sessions.csv` and `reps.csv` to Downloads/RehabLens and opens the share sheet.
- **Accessibility.** Larger text, reduced motion, an option for offline voice commands
  ("pause", "resume", "stop"), and Android back-button support.
- **Debug view.** Tap the session title bar 5 times to see FPS, latency, each metric against its
  range, and the rep state. A landmark recorder saves `.rlrec` files that can be replayed in tests.

## Status

RehabLens is a college AR/VR course project, built in five levels (see
[`CLAUDE.md`](CLAUDE.md) for the detailed state).

| Level | Scope | State |
|---|---|---|
| 1 | MediaPipe pose tracking on Android | Done, verified on a phone |
| 2 | AR Foundation camera feed | Code done, camera confirmed starting on an ARCore phone |
| 3–5 | Exercises, feedback, history, UI | Code done, **not yet verified on a device** |

The 112 EditMode tests pass (1 is skipped until labelled recordings exist). The form thresholds
are starting values and have not been tuned against real recordings.

## Requirements

- **Unity 6000.3.19f1** with Android Build Support (SDK, NDK, OpenJDK)
- **Git LFS**, because the MediaPipe models and native plugins are stored in LFS
- An Android phone that supports ARCore, running **Android 10 (API 29) or later**. Phones without
  ARCore can still use the front camera.
- `adb` (Android platform-tools) for installing builds and reading logs

## Getting started

```sh
git lfs install
git clone https://github.com/Dractum07/RehabLens.git
cd RehabLens
git checkout rehablens-app
```

1. Open the project in Unity 6000.3.19f1 and switch the platform to Android
   (File > Build Profiles).
2. On a fresh clone, create the UI assets (TextMesh Pro resources, Inter fonts, theme) with
   **RehabLens > UI > Set Up UI Assets**, or headless (see below).
3. Build the main scene with **RehabLens > Build AR Pose Tracking Scene**. Run it again after
   any UI or wiring change.
4. Build the APK with the headless APK command below. It writes `Builds/RehabLens.apk`. Then
   install it on the phone:
   ```sh
   adb install -r Builds/RehabLens.apk
   ```
5. To follow the app's logs: `adb logcat -s Unity`

## Headless commands

Close Unity first. Replace `Unity.exe` with the path to the 6000.3.19f1 Editor and run the commands
from the project root.

| Task | Arguments |
|---|---|
| UI assets (fresh clone) | `-batchmode -projectPath . -quit -executeMethod RehabLens.EditorTools.UiAssetsSetup.SetupFromCommandLine` |
| Build the scene | `-batchmode -projectPath . -quit -executeMethod RehabLens.EditorTools.ArPoseSceneBuilder.BuildFromCommandLine` |
| EditMode tests | `-batchmode -projectPath . -runTests -testPlatform EditMode -assemblyNames RehabLens.Core.Tests.EditMode -testResults results.xml` |
| UI snapshots (PNG) | `-batchmode -projectPath . -quit -executeMethod RehabLens.EditorTools.UiSnapshot.CaptureFromCommandLine -snapshotDir <dir>` |
| Android compile check | `-batchmode -projectPath . -quit -executeMethod RehabLens.EditorTools.PlayerScriptCompileCheck.CompileAndroid` |
| APK → `Builds/RehabLens.apk` | `-batchmode -projectPath . -quit -buildTarget Android -executeMethod RehabLens.EditorTools.AndroidApkBuilder.BuildFromCommandLine` |

## Project layout

All custom code lives in `Assets/Scripts/`:

| Folder | Contents |
|---|---|
| `Core/` | Pure C# logic (`RehabLens.Core` asmdef): pose math, smoothing, person selection, framing check, metric evaluation, rep counting, the session tracker, recordings, and SQLite storage in `Core/Storage/` |
| `Pose/` | `RehabPoseLandmarkerRunner`, which runs MediaPipe and publishes a `PoseFrame` for each camera frame |
| `AR/` | `ArCameraImageSource`, which feeds AR Foundation camera images into MediaPipe |
| `Feedback/` | Skeleton overlay, procedural sounds, alert audio and spoken cues |
| `App/` | `RehabAppController` (the composition root), navigation, the exercise pipeline, services, and one class per screen in `App/Screens/` |
| `UI/` | Charts, the share sheet, and the code-built UI kit in `UI/Kit/` |
| `Editor/` | Scene builder, AR rendering setup, APK builder, compile check, UI snapshots, default exercises, recording labeller |
| `Tests/EditMode/` | Unit tests and replay tests for labelled recordings |

Data assets live in `Assets/RehabLens/`:

- **Exercise configs.** `Exercises/<id>.asset` and `ExerciseCatalog.asset`. Tune them in the
  Inspector. To create or reset the defaults, use **RehabLens > Exercises**.
- **Theme.** `UI/Theme.asset` holds the colours, type and spacing.

## Tech stack

| Component | Version |
|---|---|
| Unity | 6000.3.19f1 (URP 17.3.0) |
| AR Foundation / Google ARCore XR Plugin | 6.3.5 / 6.3.5 |
| MediaPipe Unity Plugin (homuler) | 0.16.3 |
| SQLite (native `e_sqlite3` from SQLitePCLRaw 2.1.11) | 3.49.1 |
| Scripting backend | IL2CPP, ARM64 only |
| Android | min API 29; target API is set to Automatic; graphics APIs are OpenGLES3, then Vulkan |

## Known limitations

- Tested on phones only. Tablets and other screen sizes have only been checked through rendered
  UI snapshots.
- Rear-camera AR needs a phone on ARCore's supported device list. The Redmi 11 Prime 5G, for
  example, isn't on it.
- Form thresholds are starting values and haven't been measured against real users.
- If the native SQLite library fails to load on a device, history reports itself unavailable. There
  is no fallback store.

## Further documentation

- [`CLAUDE.md`](CLAUDE.md): current state, decisions and deviations from the plan
- [`LEVEL1_VERIFICATION.md`](LEVEL1_VERIFICATION.md) and
  [`LEVEL2_SETUP_GUIDE.md`](LEVEL2_SETUP_GUIDE.md): Level 1 and 2 checks
- [`LEVEL3_5_DEVICE_TEST_GUIDE.md`](LEVEL3_5_DEVICE_TEST_GUIDE.md): device test steps
- [`MONITORING_REWORK.md`](MONITORING_REWORK.md) and [`UI_REWORK.md`](UI_REWORK.md): rework notes,
  device test guides and thresholds to tune
- `RehabLens_Technical_Documentation.docx`: technical write-up
- `video/`: project explainer video ([explainroo](https://www.npmjs.com/package/explainroo) project)

## Credits

- [MediaPipe Unity Plugin](https://github.com/homuler/MediaPipeUnityPlugin) by homuler (MIT)
- Google MediaPipe pose landmarker models (Apache 2.0)
- [Inter](https://rsms.me/inter/) typeface (SIL Open Font License)
- SQLite (public domain) via [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw)
