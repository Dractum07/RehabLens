# Levels 3–5: On-Device Test Guide

> **Update 2026-10-22:** the monitoring rework changed the flow. There is no "Begin Tracking"
> button any more (the camera starts and the lighting and framing checks run automatically), and the
> thresholds, sounds and History screen are new. Use the test steps in **`MONITORING_REWORK.md`**.
> The per-exercise table below is kept for reference, but its angles are superseded by
> `Tools/generate_exercise_configs.py`.


The code for Levels 3–5 is written and its logic is unit-tested in the Editor. What the Editor
can't show is whether real landmarks from a real camera produce the angles the exercise configs
expect. This guide is the on-device pass that closes each level. Run it on the
**ARCore-supported phone** (the Redmi 11 Prime 5G has no ARCore). Tablet steps are N/A (phone-only
project, see `CLAUDE.md`).

> These levels were built **before Level 2 passed on the device**, at the user's request
> (2026-10-08). So **start with Step 0**: it is Level 2's own pass condition. If it fails, fix that
> first, because nothing later can pass without it.

## What was built

| Level | Piece | Where |
|---|---|---|
| 3 | Joint-angle / inclination / distance-ratio math | `Assets/Scripts/Core/PoseMath.cs`, `MetricEvaluator.cs` |
| 3 | Exercise config system (JSON, validated on load) | `Assets/Scripts/Core/ExerciseConfig.cs`, `ExerciseDefinition.cs` |
| 3 | 10 exercise configs | `Assets/Resources/Exercises/*.json` |
| 3 | Rep counting (hysteresis + min rep time + partial-rep detection) | `Assets/Scripts/Core/RepCounter.cs` |
| 3 | Session tracker (reps/hold time, position checks, form rules) | `Assets/Scripts/Core/ExerciseSessionTracker.cs` |
| 2→3 | Automated framing check ("stand back" calibration) | `Assets/Scripts/Core/FramingCheck.cs` |
| 3 | Runner that publishes landmarks to the app | `Assets/Scripts/Pose/RehabPoseLandmarkerRunner.cs` |
| 4 | Colour-coded limb overlay (green = good, red = fault) | `Assets/Scripts/Feedback/SkeletonFeedbackGraphic.cs` |
| 4 | Spoken cues via Android TextToSpeech, plus on-screen text | `Assets/Scripts/Feedback/CueSpeaker.cs` |
| 4 | End-of-session summary (reps, form accuracy %, key errors) | `Assets/Scripts/App/RehabAppController.cs` |
| 5 | Session history as JSON in `persistentDataPath` | `Assets/Scripts/Core/SessionHistory.cs` |
| 5 | Exercise selection, history screen, full app flow | `Assets/Scripts/App/RehabAppController.cs` |
| all | Scene generator (now builds the whole app UI) | `Assets/Scripts/Editor/ArPoseSceneBuilder.cs` |

App flow: **pick exercise → Begin Tracking (first time only: lighting check) → automatic framing
check → 3-2-1 countdown → session → auto-finish at the rep/hold target (or tap Finish) →
summary → saved to history.**

## Before building

1. Open the project and run **RehabLens > Build AR Pose Tracking Scene** (or headless, see
   `CLAUDE.md`). It regenerates `Assets/Scenes/ARPoseTracking.unity` with the new UI.
2. Optional: **RehabLens > Check Android Player Scripts Compile**. It type-checks the
   Android-only TextToSpeech code without building an APK.
3. Optional: **Window > General > Test Runner > EditMode > Run All** (the `RehabLens.Core.Tests`
   suite).
4. Build and Run to the ARCore phone (File > Build Profiles > Android).

Prop the phone upright at about waist height, 2–3 m away, in a well-lit room. Tracking assumes
the phone is upright: gravity-relative checks ("torso upright", "body horizontal") use the
screen's up direction.

---

## Step 0: Level 2 gate (camera + landmarks in our own scene)

1. Launch the app. The **RehabLens** exercise list appears.
2. Tap **Squats**. The calibration panel appears with the rear-camera feed behind it.
3. When it says to stand back, tap **Begin Tracking**.

**Pass:** the live camera feed shows, and the white MediaPipe skeleton tracks you and **sits on
your body** (wrists, shoulders, hips, knees, ankles). If the skeleton is rotated 90° or mirrored,
note which way. That's the `ArCameraImageSource.rotation` mapping, and it needs a fix before
anything else.

When this passes, record Level 2 as done in `CLAUDE.md`, with the phone model.

## Step 1: Level 3 (angles + rep counting, all 10 exercises)

For each exercise: select it, follow the on-screen setup text, wait for the countdown, then do
**10 slow, clean reps** (plank: hold 30 s). Watch the angle readout next to the exercise name in
the top bar.

| # | Exercise | Camera view | Primary angle shown | Check |
|---|---|---|---|---|
| 1 | Squats | front | knee (hip-knee-ankle) | ~170° standing, ≤100° at the bottom |
| 2 | Push-ups | side-on | elbow | ~160°+ at the top, ≤95° at the bottom |
| 3 | Lunges | front or side | lower of the two knees | ≤105° at the bottom |
| 4 | Plank | side-on | shoulder-hip-ankle line | ~170°+ when straight; timer runs only in position |
| 5 | Bicep Curls | front | more-bent elbow | ≥145° down, ≤60° up |
| 6 | Shoulder Press | front | shoulder→wrist angle from straight up (average) | ≥60° hands at shoulders, ≤25° overhead; lowering arms to your sides must **not** count |
| 7 | Jumping Jacks | front | shoulder (hip-shoulder-elbow) | ≤50° arms down, ≥135° arms up |
| 8 | Sit-ups | side-on | hip (shoulder-hip-knee) | ≥110° lying, ≤70° sitting up |
| 9 | Mountain Climbers | side-on | hip; each knee drive = 1 rep | ≤100° knee driven in |
| 10 | High Knees | front | hip; each knee lift = 1 rep | ≤115° knee up |

**Pass (per exercise):** the counter matches the reps you actually did (10 of 10; allow ±1 for
mountain climbers/high knees), and no reps count while you stand still.

**If it doesn't count:** read the angle you actually reach at the top and bottom from the
readout, then adjust `rep.restThreshold` / `rep.peakThreshold` in that exercise's JSON. Keep at
least a 25° gap between them (a unit test enforces this). If it says "Get into position"
forever, the `positionChecks` range is too strict for your camera angle. Record every change
as a deviation in `CLAUDE.md`.

## Step 2: Level 4 (live feedback, at least 3 exercises)

Recommended: **Squats, Push-ups, Bicep Curls**. For each, do a few good reps, then deliberately
break form:

- Squats: lean your chest forward at the bottom; let your knees cave in; do half-depth reps.
- Push-ups: let your hips sag; do shallow reps.
- Bicep Curls: swing your elbows forward; swing your torso; stop halfway up.

**Pass:** while form is good, the tracked limbs are **green** and the status bar says "Good
form". When form breaks, the involved limbs turn **red**, the status bar shows the cue (e.g.
"Keep your chest up."), and the phone **speaks** it. A half rep is not counted and you hear the
partial-rep cue ("Squat lower..."). Each rep number is spoken. At the target, it says "Target
reached" and the **summary** shows reps, form-accuracy %, and the errors you made.

If there's no voice: check the device's text-to-speech engine (Settings > Accessibility >
Text-to-speech) and media volume. The text cues still work without it.

## Step 3: Level 5 (end-to-end, all 10 exercises)

1. Do one full session of each of the 10 exercises **without touching the phone** between
   Countdown and Summary (sessions finish themselves at the target).
2. Open **Session History**. All 10 sessions are listed, newest first, with the right counts.
3. Force-close the app, reopen it, and check that the history is still there.

**Pass:** select → calibrate → perform → feedback → summary → saved works for all 10 with no
manual intervention mid-session.

When this passes, Level 5 is done and it's time to write `IMPLEMENTATION_LOG.md` (see the setup
guide's final step).

---

## Known risks to watch for on the device

- **Image rotation:** `ArCameraImageSource.rotation` assumes the phone is in portrait. The app
  locks orientation when tracking starts.
- **Side-on exercises:** the far-side limbs are often low-visibility. Those configs use
  `MostVisible`, but mountain climbers count the far leg less reliably.
- **Front-view knee lifts (high knees)** rely on MediaPipe's estimated depth (world z), which is
  noisier than x/y.
- **Main-thread cost:** `XRCpuImage.Convert` is synchronous (a Level 2 choice). If the frame rate
  drops badly with the overlay on, switch to `ConvertAsync`.
- **Partial-rep cue** fires if a movement goes ≥40–45% of the way and comes back. If it fires on
  normal reps, raise `partialFraction` or loosen `peakThreshold`.
