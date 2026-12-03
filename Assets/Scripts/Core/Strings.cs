using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>
  ///   The UI string table. Every user-facing sentence in the app UI comes from here by key, so a
  ///   translation is one more table (see <see cref="Use" />). Exercise names, instructions and cues
  ///   are content and live in the exercise assets. A missing key shows the key itself and logs once;
  ///   an EditMode test checks every key used in the code exists.
  /// </summary>
  public static class Strings
  {
    private static readonly HashSet<string> Reported = new HashSet<string>();
    // Null = English. (Not initialised to English: static fields initialise in textual order.)
    private static IReadOnlyDictionary<string, string> _table;

    /// <summary>Switches the table (e.g. a translated one loaded from an asset). Missing keys fall back to English.</summary>
    public static void Use(IReadOnlyDictionary<string, string> table) => _table = table;

    public static bool Has(string key) => English.ContainsKey(key);

    public static string T(string key)
    {
      if ((_table != null && _table.TryGetValue(key, out var value)) || English.TryGetValue(key, out value))
      {
        return value;
      }
      if (Reported.Add(key))
      {
        Debug.LogWarning($"[Strings] Missing string '{key}'");
      }
      return key;
    }

    public static string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);

    public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>
    {
      ["app.name"] = "RehabLens",
      ["common.back"] = "Back",
      ["common.cancel"] = "Cancel",
      ["common.done"] = "Done",
      ["common.retry"] = "Try again",
      ["common.undo"] = "Undo",
      ["common.delete"] = "Delete",
      ["common.next"] = "Next",
      ["common.skip"] = "Skip",
      ["common.settings"] = "Settings",
      ["common.close"] = "Close",
      ["common.pause"] = "Pause",
      ["back.exit"] = "Press back again to exit",

      ["home.greeting.morning"] = "Good morning",
      ["home.greeting.afternoon"] = "Good afternoon",
      ["home.greeting.evening"] = "Good evening",
      ["home.subtitle"] = "Prop your phone up, step back, and pick an exercise.",
      ["home.week"] = "This week",
      ["home.week.sessions"] = "{0} sessions",
      ["home.week.session1"] = "1 session",
      ["home.week.reps"] = "{0} reps",
      ["home.week.none"] = "No workouts yet this week",
      ["home.streak"] = "{0}-day streak",
      ["home.streak.none"] = "Start a streak today",
      ["home.exercises"] = "Exercises",
      ["home.last"] = "Last: {0} · {1}",
      ["home.never"] = "Not tried yet",
      ["home.best"] = "Best {0}",
      ["home.history"] = "History",
      ["home.loadErrors"] = "Some exercises couldn't be loaded:",

      ["goal.reps"] = "{0} reps",
      ["goal.hold"] = "{0} s hold",
      ["view.side"] = "Side view",
      ["view.front"] = "Facing camera",
      ["view.any"] = "Any angle",
      ["framing.full"] = "Full body",
      ["framing.upper"] = "Upper body",
      ["framing.lying"] = "On the floor",
      ["time.today"] = "today",
      ["time.yesterday"] = "yesterday",
      ["time.daysAgo"] = "{0} days ago",
      ["result.reps"] = "{0}/{1} reps",
      ["result.repsNoTarget"] = "{0} reps",
      ["result.hold"] = "{0}/{1}s held",
      ["result.holdNoTarget"] = "{0}s held",

      ["intro.how"] = "How to do it",
      ["intro.cues"] = "Key cues",
      ["intro.camera"] = "Camera setup",
      ["intro.start"] = "Start",
      ["intro.cameraRear"] = "Rear camera",
      ["intro.cameraFront"] = "Front camera",
      ["intro.distance.full"] = "2–3 m",
      ["intro.distance.upper"] = "1.5–2 m",
      ["intro.cameraNote"] = "The rear camera is sharper; the front camera lets you watch yourself.",

      ["ready.title"] = "Getting ready",
      ["ready.light"] = "Enough light",
      ["ready.body.full"] = "Whole body in view",
      ["ready.body.upper"] = "Upper body in view",
      ["ready.body.lying"] = "In position on the floor",
      ["ready.distance"] = "Right distance",
      ["ready.angle.side"] = "Side-on to the camera",
      ["ready.angle.front"] = "Facing the camera",
      ["ready.angle.any"] = "Any angle is fine",
      ["ready.hold"] = "Perfect. Hold still…",
      ["ready.flip"] = "Flip camera",
      ["ready.issue.dark"] = "It's too dark. Turn on a light or face a window.",
      ["ready.issue.NoPerson"] = "Step into view. The camera can't see you yet.",
      ["ready.issue.NotFullyVisible"] = "Show your whole body to the camera, in good light.",
      ["ready.issue.OutOfFrame"] = "Move to the centre of the frame.",
      ["ready.issue.NotInPosition"] = "Get into the starting position on the floor.",
      ["ready.issue.TooClose"] = "Step back so you fit in the frame.",
      ["ready.issue.TooFar"] = "Move a little closer.",
      ["ready.issue.TurnSideOn"] = "Turn side-on to the camera.",
      ["ready.issue.FaceCamera"] = "Face the camera (or turn to about 45°).",
      ["countdown.get"] = "Get ready",
      ["countdown.resume"] = "Resuming",

      ["session.paused"] = "Paused",
      ["session.pausedBackground"] = "Paused while RehabLens was in the background.",
      ["session.resume"] = "Resume",
      ["session.end"] = "End session",
      ["session.endConfirm.title"] = "End this session?",
      ["session.endConfirm.body"] = "What you've done so far will be saved to your history.",
      ["session.endConfirm.ok"] = "End and save",
      ["session.leaveConfirm.title"] = "Leave getting ready?",
      ["session.lost"] = "Step back into view. Counting is paused.",
      ["session.position"] = "Get into position",
      ["session.good"] = "Good form",
      ["session.fix"] = "Fix your form",
      ["session.rep.good"] = "Rep {0} · great form",
      ["session.rep.check"] = "Rep {0} · check your form",
      ["session.reps"] = "reps",
      ["session.seconds"] = "seconds",
      ["session.of"] = "of {0}",
      ["session.voiceHint"] = "Say “pause” or “stop”",
      ["session.speak.lost"] = "Step back into view.",
      ["session.speak.done"] = "Set complete. Great work!",

      ["camera.starting"] = "Starting the camera…",
      ["camera.loadingModel"] = "Loading the pose model…",
      ["camera.checkingAr"] = "Checking ARCore support…",
      ["camera.installingAr"] = "Installing Google Play Services for AR… Accept the prompt if one appears.",
      ["camera.unsupported.title"] = "ARCore isn't available",
      ["camera.unsupported.body"] = "This phone doesn't support Google Play Services for AR, which the rear camera needs. You can use the front camera instead.",
      ["camera.useFront"] = "Use front camera",
      ["camera.useRear"] = "Use rear camera",
      ["camera.failed.title"] = "The camera didn't start",
      ["camera.timeout.rear"] = "The rear camera didn't start ({0}). Try the front camera, or restart the app.",
      ["camera.timeout.front"] = "The front camera didn't start. Try the rear camera, or restart the app.",
      ["camera.noFront"] = "This phone has no front camera.",
      ["camera.permission.title"] = "Camera access needed",
      ["camera.permission.body"] = "RehabLens watches your movement through the camera to count reps and check your form. The video never leaves your phone.",
      ["camera.permission.allow"] = "Allow camera",
      ["camera.permission.forever"] = "Camera access is turned off for RehabLens. Open Settings > Permissions > Camera and choose Allow, then come back.",
      ["camera.permission.openSettings"] = "Open settings",
      ["camera.tracking.lost"] = "Tracking lost",

      ["summary.complete"] = "Set complete!",
      ["summary.stopped"] = "Stopped early",
      ["summary.pb"] = "New personal best",
      ["summary.reps"] = "Reps",
      ["summary.form"] = "Form",
      ["summary.duration"] = "Time",
      ["summary.avgRep"] = "Avg rep",
      ["summary.held"] = "Held in good form",
      ["summary.inPosition"] = "In position",
      ["summary.partial"] = "{0} incomplete reps weren't counted.",
      ["summary.chart"] = "Form per rep",
      ["summary.work"] = "Things to work on",
      ["summary.clean"] = "No form errors flagged. Nice work!",
      ["summary.again"] = "Do again",
      ["summary.saved"] = "Saved to your history",
      ["summary.notSaved"] = "This session couldn't be saved",
      ["chart.formAxis"] = "Form %",
      ["chart.repAxis"] = "Rep",
      ["chart.sessionAxis"] = "Session",
      ["chart.target"] = "80% target",
      ["chart.tapHint"] = "Tap a bar to see that rep",

      ["history.title"] = "History",
      ["history.all"] = "All",
      ["history.today"] = "Today",
      ["history.week"] = "This week",
      ["history.earlier"] = "Earlier",
      ["history.empty.title"] = "No sessions yet",
      ["history.empty.body"] = "Finish an exercise and it shows up here with your reps, form and progress.",
      ["history.empty.cta"] = "Choose an exercise",
      ["history.deleted"] = "Session deleted",
      ["history.clear.title"] = "Delete all history?",
      ["history.clear.body"] = "This removes every saved session from this phone. It can't be undone.",
      ["history.clear.ok"] = "Delete all",
      ["history.cleared"] = "History cleared",
      ["history.export"] = "Export CSV",
      ["history.export.empty"] = "Nothing to export yet.",
      ["history.export.subject"] = "RehabLens sessions",
      ["history.export.shared"] = "Exported {0} sessions to Downloads/RehabLens (sessions.csv, reps.csv).",
      ["history.export.saved"] = "Exported to {0}",
      ["history.export.failed"] = "Export failed: {0}",
      ["history.form"] = "{0}% form",
      ["history.stopped"] = "Stopped early",
      ["history.detail.reps"] = "Form per rep",
      ["history.detail.trend"] = "Form across sessions",
      ["history.detail.faults"] = "Flagged during the set",
      ["history.detail.noFaults"] = "Nothing was flagged in this session.",
      ["history.detail.rep"] = "Rep {0} · {1}s · {2}% form",
      ["history.detail.repFaults"] = "Flagged: {0}",
      ["history.detail.repClean"] = "No faults in this rep.",
      ["history.detail.noReps"] = "No per-rep detail for this session.",
      ["history.detail.camera"] = "{0} camera",
      ["history.detail.rear"] = "Rear",
      ["history.detail.front"] = "Front",

      ["storage.native"] = "Session history isn't available on this phone (the database library didn't load). Exercises still work, but sessions won't be saved.",
      ["storage.failed"] = "Session history couldn't be opened: {0}",
      ["storage.recovered"] = "The history file was damaged and has been set aside. New sessions save normally.",
      ["storage.imported"] = "Moved {0} sessions from the previous version into the new history.",

      ["settings.title"] = "Settings",
      ["settings.sound"] = "Sound",
      ["settings.sound.effects"] = "Sound effects",
      ["settings.sound.effects.desc"] = "Rep ticks, countdown and alerts",
      ["settings.sound.volume"] = "Effects volume",
      ["settings.voice"] = "Voice",
      ["settings.voice.counts"] = "Speak rep counts",
      ["settings.voice.cues"] = "Speak corrections",
      ["settings.voice.volume"] = "Voice volume",
      ["settings.feedback"] = "Feedback",
      ["settings.vibrate"] = "Vibration",
      ["settings.vibrate.desc"] = "A buzz on form faults and when the set is done",
      ["settings.angle"] = "Show joint angle",
      ["settings.angle.desc"] = "A small live angle readout during a session",
      ["settings.camera"] = "Camera",
      ["settings.camera.default"] = "Default camera",
      ["settings.access"] = "Accessibility",
      ["settings.largeText"] = "Larger text",
      ["settings.reduceMotion"] = "Reduce motion",
      ["settings.reduceMotion.desc"] = "Fewer animations and no confetti",
      ["settings.voiceCommands"] = "Voice commands",
      ["settings.voiceCommands.desc"] = "Say “pause”, “resume” or “stop” during a session. Uses the microphone; recognised on the phone when supported.",
      ["settings.data"] = "Data",
      ["settings.export"] = "Export history (CSV)",
      ["settings.clear"] = "Delete all history",
      ["settings.tutorial"] = "Show the introduction again",
      ["settings.about"] = "About RehabLens",

      ["about.title"] = "About",
      ["about.version"] = "Version {0}",
      ["about.body"] = "RehabLens counts your reps and checks your form with the camera. Pose tracking runs entirely on your phone; no video or data leaves it unless you export it.",
      ["about.device"] = "Device",
      ["about.storage"] = "Storage",
      ["about.log"] = "Diagnostics log",
      ["about.shareLog"] = "Share diagnostics log",
      ["about.licenses"] = "Open-source licences",
      ["about.licenses.body"] = "MediaPipe (Apache 2.0) · Inter typeface (SIL Open Font License 1.1) · SQLite (public domain) · AR Foundation and ARCore XR Plugin (Unity Companion License)",
      ["about.disclaimer"] = "Not a medical device. Stop if you feel pain, and follow your clinician's advice.",

      ["voice.noMic"] = "Microphone permission is needed for voice commands.",
      ["voice.unavailable"] = "Speech recognition isn't available on this phone.",
      ["voice.listening"] = "Listening for “pause” and “stop”",

      ["onboarding.1.title"] = "Your phone is your coach",
      ["onboarding.1.body"] = "Prop your phone up at waist height, 2-3 m away, so it can see your whole body.",
      ["onboarding.2.title"] = "Live form feedback",
      ["onboarding.2.body"] = "RehabLens counts every rep and tells you, with a sound, a spoken cue and a colour, when to fix your form.",
      ["onboarding.3.title"] = "See your progress",
      ["onboarding.3.body"] = "Every set is saved on your phone with per-rep detail, so you can watch your form improve.",
      ["onboarding.privacy"] = "The camera image is processed on your phone and never uploaded.",
      ["onboarding.start"] = "Get started",
    };
  }
}
