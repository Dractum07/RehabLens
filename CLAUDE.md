# RehabLens

Unity-based AR rehab/exercise app: real-time pose tracking (MediaPipe) + AR Foundation camera
overlay, joint-angle analysis, rep counting, live form feedback, and session history — for
guided exercise without a human supervisor watching.

**Source of truth for the build plan:** `C:\Users\user\Downloads\RehabLens_Setup_Guide_v2.md`
(5 levels, each gated on the previous working + tested on a real Android device). This file
tracks *current state* against that plan — read the setup guide for full level-by-level detail
and rationale; don't duplicate its instructions here beyond what's needed to resume work.

## Current state (as of 2026-10-22)

Editor: Unity **6000.3.19f1**.

### Level 1 — DONE

On-device verification (`LEVEL1_VERIFICATION.md`) passed in full: pose landmarks track a
person in real time via the sample "Pose Landmark Detection" scene, confirmed on the physical
**Redmi 11 Prime 5G** phone.

**Deviation (2026-09-28): phone-only testing.** No tablet is available/used. The setup guide's
"done when" criteria ask for phone + tablet at every level; per the user, all levels are
verified on the Redmi 11 Prime 5G only. Level 1 is closed on that basis. Treat every "tablet"
step in the guides (e.g. `LEVEL2_SETUP_GUIDE.md` Step 4) as N/A, and list "untested on
tablets / other screen sizes" as a known weak spot in the final `IMPLEMENTATION_LOG.md`.

Overlay alignment check (2026-09-28, phone, rear camera, sample scene, portrait): a still
T-pose screenshot shows all 33 landmarks + skeleton sitting on the correct body parts (wrists,
shoulders, hips, knees, ankles, face) with no horizontal squash/offset. An earlier 2026-09-12
screenshot that looked horizontally misaligned was motion lag, not an aspect-ratio/scaling bug.
Re-check alignment in the Level 2 AR scene, since `ArCameraImageSource` is a different image path.

Everything in Level 1 that can be checked from the filesystem is confirmed correct:
- Scripting Backend: **IL2CPP** for Android, Target Architectures: **ARM64 only**
  (`ProjectSettings/ProjectSettings.asset`)
- `minSdkVersion: 25`, `targetSdkVersion: Automatic` — installed SDK platforms are 34/36/36.1,
  so Automatic satisfies the "34+" requirement
- `Assets/Plugins/Android/AndroidManifest.xml` has the `CAMERA` permission + camera hardware
  features, and (fixed 2026-09-12) a `UnityPlayerGameActivity` launcher `<activity>` with the
  `MAIN`/`LAUNCHER` intent filter — see deviation note below
- Runtime camera permission request is already implemented in the MediaPipe sample's
  `WebCamSource.cs` (`Permission.RequestUserPermission(Permission.Camera)` on Android)
- MediaPipeUnityPlugin imported correctly (stripped release, not a full repo clone):
  `Assets/MediaPipeUnity`, `Assets/Plugins`, `Assets/StreamingAssets`, `Assets/Analyzers` under
  `Assets/`, `Packages/com.github.homuler.mediapipe/` as an embedded package
- All `pose_landmarker_*.bytes` models present in `Assets/StreamingAssets/` and correctly
  referenced by the sample's `PoseLandmarkDetectionConfig.cs`
- Sample scene exists:
  `Assets/MediaPipeUnity/Samples/Scenes/Pose Landmark Detection/Pose Landmark Detection.unity`
- `adb` (platform-tools 36.0.2) works from this machine; no device was connected at time of
  writing

`LEVEL1_VERIFICATION.md`'s sign-off checklist (platform switch, Editor webcam test, phone build,
tablet build) is checked off per the user's confirmation; the tablet item is N/A per the
phone-only deviation above.

### Level 2 — AR bridging code written; scene assembly + on-device testing still required

`Assets/Scripts/AR/` now exists (the project's first custom-script folder) with:
- `ArCameraImageSource.cs` — a `Mediapipe.Unity.ImageSource` subclass that feeds the existing
  MediaPipe sample pipeline from an AR Foundation `ARCameraManager` (rear/world-facing camera)
  instead of `WebCamTexture`. Converts each `XRCpuImage` synchronously
  (`XRCpuImage.Convert`, not `ConvertAsync` — a deliberate Level-2 scope call; revisit if Level
  4's profiling shows main-thread stalls) into a persistent RGBA32 `Texture2D`. Also exposes
  `SampleAverageBrightness()` for calibration.
- `ArImageSourceRegistrar.cs` — scene glue that builds the `ArCameraImageSource` from a scene's
  `ARCameraManager` reference and registers it with `ImageSourceProvider` before Bootstrap runs.
- `CalibrationGate.cs` — Level 2's calibration step: keeps the pose-tracking `Solution` object
  disabled until the AR feed is bright enough, then a "Begin Tracking" button starts it. The
  "stand back far enough" framing check is a static instruction for now, not automated — an
  automated version needs landmark bounding-box data that belongs to Level 3's not-yet-built
  angle/landmark logic.

To plug this in without touching Level 1's verified sample, `ImageSourceType.cs` gained one enum
value (`ArCamera`) and `ImageSourceProvider.cs` gained a registration path for it — both in
`Assets/MediaPipeUnity/Samples/Common/Scripts/`. The original sample scene, its
`AppSettings.asset`, and its `Bootstrap.prefab` are untouched.

**Steps 0–1 done (2026-09-28), generated by script:** `Assets/Scripts/Editor/ArPoseSceneBuilder.cs`
(menu **RehabLens > Build AR Pose Tracking Scene**, or headless via
`-executeMethod RehabLens.EditorTools.ArPoseSceneBuilder.BuildFromCommandLine`) created:
- `Assets/Settings/AR/ARCameraAppSettings.asset` (`_defaultImageSource: ArCamera`) and
  `Assets/Settings/AR/ARBootstrap.prefab` (→ that AppSettings). Originals untouched (verified).
- `Assets/Scenes/ARPoseTracking.unity` — a copy of the sample scene plus AR Session, XR Origin
  (the sample's Main Camera reparented under it, with `ARCameraManager`), `ArImageSourceRegistrar`
  on XR Origin, a "Calibration Panel" (`CalibrationGate` + status Text + Begin Tracking button)
  under Main Canvas, and Solution's `_bootstrapPrefab` → `ARBootstrap`. All references wired.
- Build Settings: `ARPoseTracking.unity` inserted at index 0 (launches first); sample scene
  still enabled at a later index.
Headless run compiled with zero errors. Re-running the builder overwrites these three assets.

**Design deviation:** no `ARCameraBackground` — the URP `Mobile_Renderer` has no AR background
renderer feature, and adding one would change a shared renderer asset. Instead the MediaPipe
`Screen` RawImage shows the AR CPU-image texture; `CalibrationGate` gained an optional
`_previewScreen` field so that feed is visible during calibration too. Upside: the overlay is
drawn on exactly the texture the landmarks come from.

**Still to do:** `LEVEL2_SETUP_GUIDE.md` Step 2 (Editor Play smoke test) and Step 3 (phone build
+ test); Step 4 (tablet) is N/A. **Do not mark Level 2 done until Step 3 passes on the phone.**
(Since 2026-10-08 the scene opens on the RehabLens exercise list. Calibration appears after you
pick an exercise. `LEVEL3_5_DEVICE_TEST_GUIDE.md` Step 0 is the up-to-date version of this
check.)

**BLOCKER (2026-09-28): ARCore does not support the Redmi 11 Prime 5G.** First phone build of
`ARPoseTracking` sat on "Waiting for the camera to start..." forever. Two causes found:
1. `Assets/XR/XRGeneralSettingsPerBuildTarget.asset` is empty — no XR loader enabled for Android
   (fix if ARCore is kept: Project Settings > XR Plug-in Management > Android > tick Google
   ARCore + Initialize XR on Startup, then Project Validation > Fix All).
2. `com.google.ar.core` is not installed, and the Play Store page says "This app is available
   only for your other devices" → device is not on ARCore's supported list. Sideloading the
   official APK won't help (ARCore checks the device list at session start); modded
   "ARCore for all" APKs were rejected as unsafe/unportable.
Also: the phone build predated the `_hideUntilTracking` fix — re-run the scene builder before
the next build.

**Resolved (2026-09-29): keep AR Foundation + ARCore.** The user added a second,
ARCore-supported Android phone (model not yet recorded) for Level 2+ device testing. The ARCore
XR loader is now enabled for Android (`Assets/XR/Loaders/ARCoreLoader.asset`). The first build
after that failed in ARCore's preprocess step with `ARCore Required apps using Vulkan require a
minimum SDK version of AndroidApiLevel29. Currently set to AndroidApiLevel25`. Android graphics
APIs are Vulkan then OpenGLES3, so **`minSdkVersion` must be ≥ 29** (Player > Other Settings >
Minimum API Level). Deviation from the Level 1 value of 25. Don't start Level 3 until Level 2
passes on the new phone.

**Root cause found (2026-10-08) for "Waiting for the camera to start..." on ARCore phones:**
- Android graphics APIs were Vulkan first, and the URP renderers had no
  `ARCommandBufferSupportRendererFeature`. In that setup, `ARCoreSessionSubsystem.Update`
  throws `InvalidOperationException` every frame (see the ARCore package's
  `ARCoreSessionSubsystem.cs`), so no camera frame is ever produced.
- The user saw this on a second phone that has Google Play Services for AR. Their screenshot
  was of the older Level 2 UI.
- Fix: `Assets/Scripts/Editor/ArRenderingSetup.cs`, run automatically by the scene builder
  (or via **RehabLens > Fix AR Rendering Setup**). It does two things:
  - Adds the feature to `Mobile_Renderer` and `PC_Renderer`.
  - **Deviation:** sets Android graphics APIs to **OpenGLES3, Vulkan**. GLES3 is ARCore's
    long-standing path, and the MediaPipe GPU image path only works on GLES3.
- `CalibrationGate` now shows the ARCore session state instead of a bare "Waiting..." message
  (unsupported / installing / permission), and logs each state change for `adb logcat -s Unity`.
- **Confirmed on the user's ARCore phone (2026-10-08): the camera feed now starts.**

**Upside-down feed (2026-10-08), fixed in code:**
- The first working on-device run showed the camera image rotated 180°, and the framing check
  never found the person ("Step into view").
- Cause: `ArCameraImageSource` converted with `XRCpuImage.Transformation.MirrorY`. In AR
  Foundation, `MirrorY` reverses pixels *within* each row (a left-right flip); `MirrorX` is the
  one that reverses row order. Rows were left unflipped and columns mirrored, a net 180°
  rotation, so MediaPipe was also fed an upside-down image.
- Now uses `MirrorX`. The portrait→`Rotation90` mapping is unchanged; it was correct once the
  texture is upright, matching how `WebCamSource` behaved in Level 1.
- Needs a rebuild and re-test on the phone.

### Levels 3–5 — code complete (monitoring rework 2026-10-19..22); on-device verification still required

**Deviation (2026-10-08):** at the user's explicit request ("not tested, build ahead"), Levels
3–5 were coded before Level 2 passed on the ARCore phone, overriding the working agreement's gate
for that round. On 2026-10-08 the camera started on the ARCore phone (after the Vulkan and
MirrorX fixes below) and the full app ran, but no level is marked done until its device pass.

**Monitoring rework (user brief of 2026-10-19).** Done in 8 phases, each compiled in Editor and
Android-player variants. Deliverables doc: **`MONITORING_REWORK.md`** (changed files, per-phase
summary, device test steps, deviations, thresholds to tune). The short version:
1. **Lifecycle** (`App/ExercisePipeline.cs`): camera, AR session and inference run only on the
   exercise screen. They are started on entry and stopped on Home/History/Settings/Summary,
   which releases the camera and clears the pose. The sample's 3D annotation skeleton was the
   frozen skeleton seen over the menus; it is disabled. `CalibrationGate` is deleted; its
   lighting check now runs automatically in "Getting ready".
2. **Preview and skeleton:** AutoFit Expand (fill + crop). New `SkeletonFeedbackGraphic`: thin
   lines and small dots in screen px, visibility < 0.5 hidden, green/red per fault. One Euro
   smoothing (`Core/PoseSmoothing.cs`). `Core/PoseSelector.cs` picks the largest person and locks
   on. Front/rear toggle: the front camera uses the sample's `WebCamSource` (ARCore offers the
   front camera only with face tracking).
3. **Getting ready:** `Core/FramingCheck.cs` measures against the visible screen: body 50–90% of
   the height (lying exercises: of the width, checked once in position), visibility ≥ 0.6,
   side-on/front check. Config fields `framing` (FullBody/UpperBody/Lying), `cameraView`,
   `cameraHint`. Guidance goes in the top bar, instructions in a bottom panel, then a 3-2-1 with beeps.
4. **Reps and form:**
   - New metric types: `SignedOffset` (hip sag/pike), `VerticalOffset` (wrists above head,
     knee at hip height) and `AheadOffset` (knee past toes).
   - Rep `peakChecks`/`restChecks` gate a rep on the full movement. Checks without a cue mean
     "engaged"; see `ExerciseConfig.cs`.
   - Faults must persist 0.4 s (0.25 s for peak-phase rules) and clear after 0.3 s in range.
   - Per-rep records. The plank timer runs only in good form.
   - One form-% definition, documented in `ExerciseSessionTracker`.
   - *(Superseded 2026-10-22: configs are now ScriptableObject assets, see the UI rework below.)*
5. **Sound and alerts:**
   - `Feedback/SoundBank.cs` (procedural clips) and `Feedback/FeedbackAudio.cs` (SFX and alert
     sources; alerts take priority).
   - TTS volume via a Bundle.
   - `App/UserSettings.cs` (PlayerPrefs) and `App/SettingsView.cs`.
   - Fault alert: sound, red banner, spoken cue and `Handheld.Vibrate`, with a 3.5 s per-cue
     cooldown. There is also a corrected chime and a pose-lost alert after 1.5 s.
   - Manifest gained `VIBRATE`. The audio DSP buffer is set to 256.
   - **Deviation:** no AudioMixer asset, because Unity has no public API to create one; the
     optional mixer fields are documented.
6. **Storage v2** (`Core/SessionHistory.cs`; *superseded 2026-10-22 by SQLite, see below*):
   - `schemaVersion` 2 with sessionId, start/end, status, per-rep entries, faultCounts, camera
     and appVersion.
   - v1 files are migrated on load.
   - Sessions are upserted by id, and saved on finish, on pause and on quit.
   - Delete, clear, and CSV/JSON export.
7. **History UI:**
   - `App/HistoryView.cs`: summary header, filter, cards, detail screen with per-rep and trend
     charts (`UI/BarChartGraphic.cs`, `UI/LineChartGraphic.cs`).
   - Confirm dialog (`UI/ConfirmDialog.cs`).
   - Share-sheet export as text (`UI/AndroidShare.cs`; no FileProvider needed). Files are also
     written to `persistentDataPath/exports`.
8. **Debug:**
   - `App/DebugOverlay.cs` (tap the session title bar 5×) shows FPS, pose rate, latency, every
     metric vs its range, rep state and visibility.
   - The landmark recorder writes binary `.rlrec` (`Core/LandmarkRecording.cs`; JSON until 2026-10-22).
   - `Tests/EditMode/RecordingReplayTests.cs` replays labelled recordings from
     `Tests/EditMode/Recordings/` (see the README there).
   - `Editor/UiSnapshot.cs` renders every screen to PNG headless, so layouts can be checked
     without a device.

Status 2026-10-22:
- **83 EditMode tests: 82 pass, 1 skipped** (no recordings yet).
- Scene regenerated, and UI snapshots reviewed.
- APK rebuilt (see `MONITORING_REWORK.md` for the result).
- **None of it is device-verified.**

### UI and app-handling rework, no JSON (2026-10-22): code complete, not device-verified

User brief: improve the UI and the app's handling, and remove JSON. Full deliverables are in
**`UI_REWORK.md`**: per-phase summary, before/after screenshots in `Docs/UiRework/`, a device test
guide, migration notes, deviations and limitations.

**What changed:**
- **Exercise configs:**
  - ScriptableObjects: `Assets/RehabLens/Exercises/<id>.asset` plus `ExerciseCatalog.asset`.
  - Tune them in the Inspector. Defaults come from `Editor/DefaultExercises.cs` (menu RehabLens > Exercises).
  - The Python generator and the JSON configs are deleted.
- **Session history in SQLite:**
  - `Core/Storage/` holds a thin P/Invoke wrapper over the native `e_sqlite3` in `Assets/Plugins/SQLite`,
    from SQLitePCLRaw 2.1.11 (SQLite 3.49.1): arm64 `.so` for Android, x64 `.dll` for the Editor.
  - Schema-versioned migrations, WAL, transactions, upsert.
  - The old `session_history.json` is imported once, then renamed `.imported`.
  - Export is CSV only: `sessions.csv` + `reps.csv` go to Downloads/RehabLens through MediaStore, then
    the share sheet.
  - Recordings are binary `.rlrec`, labelled with RehabLens > Label Recordings.
- **Deviation from the working agreement below:** the agreement preferred JSON over SQLite. The user
  explicitly asked for no JSON, so SQLite is used without an ORM. If the native library fails on a
  device, history reports itself unavailable; there is deliberately no JSON fallback.
- **UI:**
  - Built in code at runtime from a UI kit (`UI/Kit/`) and `Assets/RehabLens/UI/Theme.asset`.
  - TextMesh Pro with Inter (OFL).
  - Canvas reference 1080×2400 with match 0.5, plus a SafeArea.
  - Screens live in `App/Screens/`, managed by `App/Navigator.cs`, with services created by
    `App/RehabAppController.cs` (the composition root).
  - Android back is handled. Going to the background pauses a set, and resume goes through a 3-2-1.
  - Designed permission, camera and storage states.
  - Optional offline voice commands (adds `RECORD_AUDIO`).
  - Larger text and reduce motion.
  - All UI strings live in `Core/Strings.cs`.
- **Status 2026-10-22:**
  - 103 EditMode tests: 102 pass, 1 skipped (no recordings).
  - 69 UI snapshots: 23 screens and states × phone, tablet and large text, reviewed.
  - **APK not rebuilt:** the headless build was stopped by the system for low memory. The
    `Rehablens.apk` in the root predates this rework.
  - **Not run on the phone yet**; follow `UI_REWORK.md` §7.
- **Bug-fix pass 2026-10-28** (`UI_REWORK.md` §0):
  - 14 fixes. The main ones:
    - Permission callbacks now hop to the main thread (`App/MainThread.cs`).
    - Stale dialogs and stale permission answers are ignored or dismissed.
    - Voice-recognizer restarts back off.
    - Paused time is excluded from a rep.
    - History-open failures never break app start.
    - The drag threshold scales with screen density.
    - Settings reads are cached.
  - Compiles in both variants.
  - **Unity tests and the APK build couldn't run:** headless Unity exits with code 198, "No valid
    Unity Editor license found". Reactivate the licence in Unity Hub first.

### Review, team split and video (2026-12-01)

- **Seven bugs fixed:**
  - Tracking gaps and pauses no longer count towards debounce timers or rep duration. This also
    replaces the ineffective 10-28 fix #6.
  - The gated-miss cue is read after the counter update, and stored per side.
  - New `Core/PoseHold.cs`: a 0.3 s grace so one dropped detection doesn't blink the skeleton or
    reset getting-ready.
  - A failed GPU readback now returns its `TextureFrame` to the pool.
  - The "denied for good" camera panel also offers Allow camera.
  - Voice "stop", quit and hide also cover the resume countdown.
- **Tests:** the Unity licence works again. 112 EditMode tests: 111 pass, 1 skipped (no
  recordings). Android compile check passed; 69 UI snapshots rendered. **Still not device-verified.**
- **Team split:** a logical four-part ownership (no files moved), documented in the Claude doc
  "RehabLens: Team Work Split".
- **Video:** `video/` is an explainroo 0.6.2 project (`script.md`, `scenes.js`, `video.json`;
  output in `video/out/`). Its app screens are UiSnapshot previews with sample data. Re-render with
  `npx explainroo@0.6.2 render video` (needs Node, ffmpeg and Chrome).
- **Skills:** six skills from mattpocock/skills are in `.claude/skills/` (see its README).
- **Git (2026-12-01):** at the user's request, everything was committed on branch `rehablens-app`
  and pushed to the private repo `github.com/Dractum07/RehabLens` (not yet merged into `main`).
  `.gitattributes` now covers `*.bytes`, `*.aar`, `*.dylib` and the iOS framework binary with LFS.
  The older notes elsewhere in this file about untracked assets and missing LFS rules are outdated.

**Thresholds are starting values from the brief, not measured.** Tune them with the debug view
and recorder, and record each change as a deviation here.

Layout (all under `Assets/Scripts/`):
- `Core/`: the `RehabLens.Core` asmdef, pure C#.
- `Tests/EditMode/`.
- `Pose/RehabPoseLandmarkerRunner.cs`: a copy of the sample loop. It publishes `PoseFrame`s,
  selects one person from 2 candidates, and doesn't auto-start.
- `Feedback/`, `App/`, `UI/`.
- `Editor/`: scene builder, AR rendering/audio setup, APK builder, Android compile check,
  UI snapshot, UI asset setup, default exercise assets, recording label window.
- `UI/Kit/` (design system) and `App/Screens/` (one class per screen).
- **Re-run the scene builder after any UI/wiring change.**

`Assets/Plugins/Android/AndroidManifest.xml` has `<queries>` entries for `TTS_SERVICE` and
`android.speech.RecognitionService`, and the `VIBRATE` and `RECORD_AUDIO` permissions (the latter is
requested only when voice commands are turned on). Because `useCustomMainManifest` is on, anything new must be added by hand.

Headless commands (Unity closed). Check `Temp/UnityLockfile` *and* whether a `Unity.exe
-projectpath` process exists: a stale lockfile is left when the Editor doesn't exit cleanly.
`unity.exe serve` is the Hub helper, not the Editor.
- UI assets (TMP resources, Inter font assets, Theme; run first on a fresh clone): `... -quit -executeMethod RehabLens.EditorTools.UiAssetsSetup.SetupFromCommandLine`
- Tests: `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -assemblyNames RehabLens.Core.Tests.EditMode -testResults <file>`
- Scene: `... -executeMethod RehabLens.EditorTools.ArPoseSceneBuilder.BuildFromCommandLine`
- UI snapshots: `... -executeMethod RehabLens.EditorTools.UiSnapshot.CaptureFromCommandLine -snapshotDir <dir>`
- Android compile check: `... -executeMethod RehabLens.EditorTools.PlayerScriptCompileCheck.CompileAndroid`
- APK: `... -buildTarget Android -executeMethod RehabLens.EditorTools.AndroidApkBuilder.BuildFromCommandLine`
- In PowerShell, variable names are case-insensitive (`$p` and `$P` are the same variable).

**Gotcha:** the shell's working directory drifts between tool calls. A relative-path generator
once wrote stray configs into the MediaPipe package, and Unity loads `Resources/` folders inside
packages too. Always use absolute paths.

**Deviation (2026-09-12):** first on-device build+deploy failed with
`DeploymentOperationFailedException: No activity in the manifest with action MAIN and category
LAUNCHER`. Root cause: `ProjectSettings/ProjectSettings.asset` has `useCustomMainManifest: 1`,
which makes `Assets/Plugins/Android/AndroidManifest.xml` *replace* Unity's default manifest
entirely (not merge with it) — and that file's `<application>` block was empty, so the built APK
had no launcher activity at all. Also relevant: `androidApplicationEntry: 2` in the same file
means the project targets **GameActivity**, not the older `UnityPlayerActivity`. Fixed by adding
a `com.unity3d.player.UnityPlayerGameActivity` activity (theme `BaseUnityGameActivityTheme`,
`android:exported="true"` — required on API 31+ for any activity with an intent filter, and
`targetSdkVersion: Automatic` resolves to 34+ here) with the `MAIN`/`LAUNCHER` intent filter and
the `unityplayer.UnityActivity` / `android.app.lib_name` meta-data, matching Unity
6000.3.19f1's own default template at
`Editor/Data/PlaybackEngines/AndroidPlayer/Apk/UnityManifest.xml`. **Takeaway for later custom
manifest edits:** because `useCustomMainManifest` is on, anything Unity would normally inject by
default (launcher activity, themes, etc.) must be hand-maintained in this file — nothing merges
in silently.

Git: repo initialized with one commit ("Initial check-in"). Default Unity project template
files (Readme, TutorialInfo, HubForceResolve editor script) are being removed. MediaPipeUnity,
Plugins, StreamingAssets, XR, Analyzers folders plus the embedded mediapipe package are
currently untracked (`??` in git status) — **not yet committed**. No `.gitattributes` / Git LFS
tracking has been set up yet for the `.bytes` model files or native `.so`/`.aar` binaries under
`Assets/Plugins`, despite the setup guide flagging this as needed before the first big commit.

## Working agreement

- Follow the 5 levels in the setup guide in order; don't start a level's work until the
  previous level's "done when" criterion is met and tested on a real device (not just Editor).
- Don't blindly bump NDK, AR Foundation, or ARCore XR Plugin versions — check compatibility
  first (setup guide calls this out explicitly as a past source of breakage).
- ~~Prefer plain JSON over SQLite for session storage.~~ Overridden by the user on 2026-10-22 ("don't
  use JSON"). History is SQLite through a thin P/Invoke wrapper (see the UI rework section). Keep the
  native-library risk in mind: verify `libe_sqlite3.so` loads on each new test device.
- Set up Git LFS for `*.bytes` and native `.so`/`.aar` plugin binaries before committing the
  MediaPipe assets that are currently untracked.
- When all 5 levels are done, create `IMPLEMENTATION_LOG.md` per the setup guide's final-step
  instructions (completion dates, deviations, known weak spots, final version numbers, fresh-clone
  setup instructions).

## Update this file when

- A Phase 0 checklist box gets verified/checked off, or a version actually used changes.
- A level's "done when" criterion is met (record what was verified and on which devices).
- Any deviation from the setup guide happens (different exercise swapped in, config changed,
  architecture choice diverges from the guide's recommendation).
- Custom scripts/scenes get added, so this file's "current state" section stays accurate for
  the next session instead of going stale.
