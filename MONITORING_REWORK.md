# Monitoring Rework (brief of 2026-10-19): Deliverables

> **Update 2026-10-22: parts of this document are superseded by `UI_REWORK.md`** (the UI and
> app-handling rework, which removed JSON):
> - Exercise configs are ScriptableObject assets; the Python generator and the JSON configs are gone.
> - Session history is in SQLite; the old JSON file is imported once.
> - Export is CSV only (sessions.csv + reps.csv).
> - Recordings are binary `.rlrec`.
> - `HistoryView`, `SettingsView` and `ConfirmDialog` were replaced by the screens in `App/Screens/`.
>
> The monitoring logic described here is unchanged: lifecycle, framing, rep counting, fault
> persistence, alerts and thresholds.

Status (2026-10-22):
- All 8 phases are implemented. Every phase was compiled in both the Editor and Android-player
  variants.
- **83 EditMode tests: 82 pass, 1 skipped** (the replay placeholder, until you add recordings).
- The scene was regenerated, and every screen was rendered headless (`Editor/UiSnapshot.cs`)
  and checked.
- `Builds/RehabLens.apk` was rebuilt: 0 errors.
- **Nothing here is verified on a device yet.** The test steps are at the end.

## Audit findings (root causes)

| # | Bug | Root cause (confirmed in code) | Fix |
|---|---|---|---|
| 1 | Frozen skeleton on Home/History | The sample's annotation skeleton is 3D meshes and LineRenderers, not UI, so panels can't cover it. The runner was only *paused* in menus, so the last pose stayed drawn and the AR session kept the camera open. | Sample annotation disabled. `ExercisePipeline` stops inference, disables the AR session / WebCamTexture and hides the preview whenever the exercise screen closes. |
| 2 | Thick white bars, orange/cyan dots, boxy torso | The sample prefab's default style. Our overlay drew knee-knee/ankle-ankle "ratio" lines. No visibility filter or smoothing. | New thin skeleton (~3.5 px lines, ~6 px dots at 1080 px, anatomical bones only), hidden below 0.5 visibility, One Euro smoothing. |
| 3 | Text over the person; dark bands; distant person tracked | Prompt panel at screen centre. `AutoFit` mode *Shrink* (letterbox). `numPoses = 1` takes MediaPipe's most confident detection, not the biggest person. | Guidance in a top bar, instructions in a bottom panel. AutoFit *Expand* (fill + crop). 2 candidates, largest selected and locked on. |
| 4 | "2/10 reps, 50% form, 2:13" | `reachedTarget = false` means the session was stopped with Finish/Back (no auto-stop before the target). The missed reps came from: squats not reaching 100° being counted as *partial* (never shown in History), frames with ankle/knee visibility < 0.5 being dropped, and possibly the pre-fix upside-down image breaking the torso check. | Debug view shows every metric live. A landmark recorder plus replay tests let thresholds be tuned from real data. Partial reps are now in History, and every rep's faults/score are stored. |
| 5 | History was a text dump | A single `Text` in a ScrollRect. | Cards, filter, detail screen with charts, delete/clear, export. |

## Per-phase summary

1. **Lifecycle and scoping.**
   - New `App/ExercisePipeline.cs`.
   - The runner no longer auto-starts or draws the sample skeleton, and clears its pose on stop.
   - The AR session is saved disabled.
   - `CalibrationGate` was removed; its lighting check now runs automatically during "Getting ready".
2. **Preview and skeleton.**
   - AutoFit *Expand*.
   - `SkeletonFeedbackGraphic` rewritten: sizes in screen pixels, visibility fade, green
     measured limbs and red faulty joints while assessing.
   - `Core/PoseSmoothing.cs` (One Euro per landmark) and `Core/PoseSelector.cs` (largest
     person + lock-on).
   - Front/rear toggle, persisted, with the front camera mirrored.
3. **Getting ready.**
   - `FramingCheck` rewritten against the visible screen: standing 50–90% of the height,
     upper body 30–85%, lying exercises 50–95% of the width (checked once in position).
   - Visibility ≥ 0.6, side-on/facing check.
   - Per-exercise `cameraView` and `cameraHint`.
   - 3-2-1 countdown with beeps.
4. **Reps and form.**
   - New metrics: `SignedOffset`, `VerticalOffset`, `AheadOffset`.
   - Rep peak/rest gates (full range plus a return to the start position).
   - Fault persistence, per-rep records, and a plank timer that runs only in good form.
   - The form-% definition is documented in `ExerciseSessionTracker`.
   - Your thresholds, in `Tools/generate_exercise_configs.py`.
5. **Sound and alerts.**
   - Procedural clips and `FeedbackAudio` (alerts take priority).
   - Spoken counts and cues with volume.
   - Fault alert: sound, red banner, red joints, speech and vibration, with a 3.5 s per-cue
     cooldown. A corrected chime, and a pose-lost alert after 1.5 s (counting pauses).
   - Plank beeps every 10 s and in the last 5 s.
   - Settings screen (persisted).
   - `VIBRATE` permission; audio DSP buffer 256.
6. **Storage v2.**
   - `schemaVersion` 2 with the full schema, including per-rep entries.
   - v1 files are migrated on load.
   - Upsert by sessionId; saved on finish, pause and quit.
   - Delete, clear, and CSV/JSON export.
7. **History UI.**
   - Summary header (sessions, reps, 7-day average form), exercise filter, cards (newest first).
   - Detail screen: per-rep form bar chart, form trend for that exercise, faults, average rep time.
   - Delete one / clear all with confirmation.
   - Export through the share sheet.
8. **Debug, recorder, tests.**
   - Hidden debug view: tap the session title bar 5×.
   - Landmark recorder to JSON.
   - Replay tests.
   - Fewer per-frame allocations: tracker LINQ removed, HUD text only updated on change.
   - Headless UI snapshot tool.

## Changed / added files

New:
- `Assets/Scripts/App/`: `ExercisePipeline.cs`, `UserSettings.cs`, `SettingsView.cs`,
  `HistoryView.cs`, `DebugOverlay.cs`, `DebugToggleHotspot.cs`
- `Assets/Scripts/Core/`: `PoseSmoothing.cs`, `PoseSelector.cs`, `LandmarkRecording.cs`
- `Assets/Scripts/Feedback/`: `SoundBank.cs`, `FeedbackAudio.cs`
- `Assets/Scripts/UI/`: `BarChartGraphic.cs`, `LineChartGraphic.cs`, `ConfirmDialog.cs`,
  `AndroidShare.cs`
- `Assets/Scripts/Editor/UiSnapshot.cs`
- `Assets/Scripts/Tests/EditMode/`: `PoseSmoothingTests.cs`, `ExerciseRulesTests.cs`,
  `RecordingReplayTests.cs`, `Recordings/README.txt`
- `Tools/generate_exercise_configs.py`
- `MONITORING_REWORK.md` (this file)

Rewritten or modified:
- **App and runtime:** `App/RehabAppController.cs`, `Pose/RehabPoseLandmarkerRunner.cs`,
  `Feedback/SkeletonFeedbackGraphic.cs`, `Feedback/CueSpeaker.cs`.
- **Core logic:**
  - `Core/FramingCheck.cs`
  - `Core/RepCounter.cs`
  - `Core/ExerciseSessionTracker.cs`
  - `Core/SessionHistory.cs`
  - `Core/ExerciseConfig.cs`
  - `Core/ExerciseDefinition.cs`
  - `Core/MetricEvaluator.cs`
  - `Core/PoseMath.cs`
- **Editor tools:** `Editor/ArPoseSceneBuilder.cs`, `Editor/ArRenderingSetup.cs`.
- **Tests:** `Tests/EditMode/FramingCheckTests.cs`, `SessionHistoryTests.cs`,
  `ExerciseSessionTrackerTests.cs`.
- **Comments only:** `AR/ArCameraImageSource.cs`, `AR/ArImageSourceRegistrar.cs`.
- **Data and settings:**
  - all 10 `Assets/Resources/Exercises/*.json`
  - `Assets/Plugins/Android/AndroidManifest.xml`
  - `ProjectSettings/AudioManager.asset`
  - `Assets/Scenes/ARPoseTracking.unity` (regenerated)

Deleted: `Assets/Scripts/AR/CalibrationGate.cs`.

## Deviations from the brief

- **numPoses:** MediaPipe returns up to **2** candidates and the app tracks **one**, the largest,
  locked on while plausible. With numPoses = 1 MediaPipe alone chooses the most *confident*
  person, and that's what locked onto a distant person in your class photo. The cost is extra
  landmark inference only while a second person is visible. It's set by `_maxCandidatePoses`
  on the runner.
- **AudioMixer:** Unity has no public API to create a mixer asset from a script. SFX and alerts
  use per-source volume; voice volume is applied per utterance in TextToSpeech, which is
  outside Unity's audio. `FeedbackAudio` has optional mixer/group fields: create a mixer with
  SFX and Voice groups and expose `SfxVolume` / `VoiceVolume` (dB) to route through it.
- **Front camera:** uses `WebCamTexture` (MediaPipe's `WebCamSource`) with the AR session off.
  ARCore only provides the front camera together with face tracking.
- **Export:** shared as text through the share sheet, with no FileProvider, so the custom
  manifest needs no `<provider>`. A copy is always written to `persistentDataPath/exports/`.
- **Lunges** are now side-on, because "knee past toes" needs a side view.
- **Floor exercises** (push-up, plank, sit-up, mountain climbers) are framed once you're in
  position, across the screen width. In portrait, someone standing at 50–90% of the height
  would not fit lying down.
- **High knees** count on knee height relative to the hip (in torso lengths), not an angle.
- **Shoulder press:** counted on the elbow angle (≤100° → ≥160°), gated on hands above the
  shoulders ("engaged") and wrists above the head (reported when missed).
- **Fault persistence** is 0.4 s, or 0.25 s for faults checked only at the bottom of a rep,
  which often lasts less than 0.4 s.
- **Form %:** reps = clean reps ÷ counted reps. A rep is clean when no fault persisted during
  it. Hold = good-form seconds ÷ seconds in position. Per-rep score = share of the rep's frames
  with no fault active.

## How to test on the phone

Install with `adb install -r Builds/RehabLens.apk`. Prop the phone upright in portrait, in good light.

1. **Lifecycle (Goal 1, acceptance 1):**
   - Open an exercise and let the camera start, then press **Back**.
   - Home must show no skeleton.
   - The camera indicator / privacy dot must turn off within a second or two.
   - Repeat from History and Settings.
2. **Preview and skeleton:**
   - The image fills the screen with no dark bands, and isn't stretched.
   - Thin lines and small dots sit on your body. Raise your right arm: on the rear camera it
     appears on the image's left.
   - Tap **Flip camera**: the front view is mirrored like a mirror and the skeleton still fits.
   - Stand still: no visible jitter.
   - With a second person further back, it must keep tracking you.
3. **Getting ready:**
   - Too close gives "Step back". Too far gives "Move closer". Partly out of frame gives "Show
     your full body". Facing the camera for a push-up gives "Turn side-on".
   - All text stays in the top and bottom bars.
   - When framed: beep, beep, beep, a go sound, then the session starts.
4. **Reps (Goal 2, acceptance 3):**
   - Do 10 clean reps of each exercise: the count must be 10 ± 1, with one tick per rep and a
     different sound on reps 5 and 10.
   - Half reps must *not* count and should give the "go lower"-style cue.
   - For jumping jacks, arms up with feet together is not a rep ("Jump your feet wider").
5. **Alerts (Goal 4, acceptance 4):**
   - Squat with your knees caving, or let your hips sag in a plank. Within about 1 s you should
     get the buzz alert, a red banner with the cue, red joints, the spoken cue and a vibration.
   - Holding the fault repeats it at most every 3.5 s.
   - Fixing it plays a soft chime, and the plank timer only advances while your form is good.
   - Walk out of view for 2 s: you get the alert, counting pauses, and a chime when you're back.
6. **Sound settings:** Home → Sound & Settings. Mute, the volumes, speech and vibration all
   take effect and survive an app restart.
7. **History (Goal 5, acceptance 5):**
   - Finish one session, stop another early with Finish, and swipe-kill a third mid-session.
   - Reopen the app: all three are in History. The killed one shows "Stopped early" with its
     reps so far.
   - Open a card to see the per-rep chart, trend and faults.
   - Try the filter, Export CSV/JSON (the share sheet should open), delete one, and clear all.
     Each delete must ask for confirmation.
8. **Debug and recordings:**
   - Tap the session title bar 5×. Check FPS (aim for 25–30) and latency.
   - Watch each metric's value against its range while you move.
   - Tap **Record landmarks**, do a set, and stop.
   - `adb pull /sdcard/Android/data/com.rehablens.app/files/recordings`, label the file and add
     it to `Assets/Scripts/Tests/EditMode/Recordings/` (see the README there).

## Known limitations and thresholds still to tune

- **All thresholds are the brief's starting values and are untested on a body.** Tune them in
  `Tools/generate_exercise_configs.py`, regenerate, and confirm with recordings. The ones most
  likely to need work:
  - squat top 165°
  - push-up bottom 90°
  - hip-line offsets ±0.09 / ±0.066
  - knee-past-toes 0.25 foot lengths
  - high-knees rest -0.55 / peak -0.05 torso lengths
  - jumping-jack feet ratio ≥ 1.5 / ≤ 1.1
  - framing 50–90%
- **Latency:** live-stream results arrive a few frames after the image on screen, so the skeleton
  trails very fast movement. Smoothing doesn't remove that. If it's distracting, the next step
  is displaying the same frame that was sent to inference.
- **Upright-phone assumption:** gravity-based checks (torso lean, hip line, knee height) assume
  the phone stands upright in portrait. A tilted phone shifts them.
- **Side-on far limbs** often have low visibility. Mountain climbers count the far leg less
  reliably.
- **Main-thread conversion:** `XRCpuImage.Convert` is still synchronous. If the debug FPS is
  under 25, switch to `ConvertAsync`.
- **Device coverage:** only the ARCore phone has been used; tablets are untested (the layouts
  are anchor-based). TextToSpeech voices vary by device. Very large histories (hundreds of
  sessions) export to a file instead of the share sheet (Android's ~1 MB intent limit).
