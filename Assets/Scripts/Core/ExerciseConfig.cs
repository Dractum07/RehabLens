using System;
using UnityEngine;

namespace RehabLens.Core
{
  // The editable shape of one exercise. It lives inside an ExerciseDefinitionAsset (a
  // ScriptableObject edited in the Inspector) and is validated by ExerciseDefinition.Compile.
  // Joint lists are written with left-side landmarks; "Average/Min/Max/MostVisible" mirror them
  // to the right side automatically.

  [Serializable]
  public class ExerciseConfig
  {
    [Tooltip("Stable identifier, stored in session history (e.g. \"squat\"). Don't change it once sessions exist.")]
    public string id;
    public string displayName;
    [Tooltip("Position in the exercise list.")]
    public int order;
    [Tooltip("Reps: count repetitions. Hold: time a static position (plank).")]
    public ExerciseMode mode;
    [Tooltip("FullBody (standing), UpperBody, or Lying (floor exercises, framed once in position).")]
    public FramingMode framing;
    [Tooltip("The camera view the getting-ready check asks for.")]
    public CameraView cameraView;
    [Tooltip("Where to put the phone, shown while getting ready.")]
    [TextArea(2, 4)] public string cameraHint;
    [Tooltip("How to do the exercise, shown on the intro screen and while getting ready.")]
    [TextArea(2, 5)] public string instructions;
    [Tooltip("Short form cues shown as bullet points on the intro screen.")]
    public string[] keyCues = Array.Empty<string>();
    [Tooltip("Reps: the metric whose rest→peak→rest cycle is one rep. Hold: the metric shown while holding.")]
    public MetricConfig primary = new MetricConfig();
    public RepSettings rep = new RepSettings();
    public HoldSettings hold = new HoldSettings();
    [Tooltip("All must pass before reps/hold time count (e.g. body horizontal for a plank).")]
    public RangeCheck[] positionChecks = Array.Empty<RangeCheck>();
    [Tooltip("Shown while the position checks fail.")]
    [TextArea(1, 3)] public string positionHint;
    public FormRule[] formRules = Array.Empty<FormRule>();
  }

  [Serializable]
  public class MetricConfig
  {
    [Tooltip(
      "Angle: 3 joints, angle at the middle one (degrees).\n" +
      "DistanceRatio: 4 joints, |j0-j1| / |j2-j3|.\n" +
      "Inclination: 2 joints, angle of j0→j1 from straight up (degrees).\n" +
      "SignedOffset: 3 joints, how far j1 sits above (+) / below (-) the line j0→j2, in line lengths.\n" +
      "VerticalOffset: 2 joints, height of j1 above j0, in torso lengths.\n" +
      "AheadOffset: 3 joints (heel, toe, knee), knee past the toes, in foot lengths.")]
    public MetricType type;
    [Tooltip("Left-side landmarks; mirrored to the right side by the side mode.")]
    public PoseLandmark[] joints = Array.Empty<PoseLandmark>();
    [Tooltip("Left/Right: one side. Average/Min/Max: combine both sides. MostVisible: the side the camera sees best. Fixed: joints exactly as listed.")]
    public MetricSide side = MetricSide.Average;
    [Tooltip("World: 3D metric landmarks. Image: 2D pixels. The 2D posture metrics always use the upright screen view.")]
    public MetricSpace space = MetricSpace.World;
  }

  [Serializable]
  public class RepSettings
  {
    [Tooltip("The metric must get back past this value for a rep to finish (e.g. knee ≥ 165° standing).")]
    public float restThreshold;
    [Tooltip("The metric must reach past this value for a rep to count (e.g. knee ≤ 100°). May be above or below the rest threshold.")]
    public float peakThreshold;
    [Tooltip("Faster rest→peak→rest cycles are treated as tracking jitter.")]
    [Min(0f)] public float minRepSeconds = 0.5f;
    [Tooltip("Count left and right separately and add them up (alternating exercises).")]
    public bool perSide;
    [Tooltip("Said when a movement goes partway (≥ partialFraction) but misses the peak.")]
    public string partialCue;
    [Range(0.05f, 0.95f)] public float partialFraction = 0.4f;
    [Tooltip("The session finishes automatically at this many reps (0 = no target).")]
    [Min(0)] public int targetReps = 10;
    [Tooltip("Extra conditions for the peak to count. With a cue: missing it is reported with that cue. Without a cue: whether the movement is being attempted at all.")]
    public RangeCheck[] peakChecks = Array.Empty<RangeCheck>();
    [Tooltip("Extra conditions for being back at the start position (e.g. feet together).")]
    public RangeCheck[] restChecks = Array.Empty<RangeCheck>();
  }

  [Serializable]
  public class HoldSettings
  {
    [Tooltip("The session finishes automatically after holding this long in good form (0 = no target).")]
    [Min(0f)] public float targetSeconds = 30f;
  }

  [Serializable]
  public class RangeCheck
  {
    public MetricConfig metric = new MetricConfig();
    public float min;
    public float max;
    [Tooltip("Optional: what to tell the user when this check fails (rep peak checks).")]
    public string cue;
  }

  [Serializable]
  public class FormRule
  {
    [Tooltip("Unique within the exercise; used in recordings and logs.")]
    public string id;
    public MetricConfig metric = new MetricConfig();
    [Tooltip("Good form keeps the metric within [min, max].")]
    public float min;
    public float max;
    [Tooltip("Any, Rest, Moving (anywhere outside rest) or Peak.")]
    public RulePhase phase;
    [Tooltip("The corrective cue shown, spoken and stored in history.")]
    public string cue;
    [Tooltip("How long the metric must stay out of range before the fault is reported (~0.4 s; less for Peak rules).")]
    [Min(0f)] public float minDurationSeconds = 0.4f;
    [Tooltip("Joints coloured red while the fault is active (left-side names, mirrored like the metric). Empty = the metric's joints.")]
    public PoseLandmark[] highlight = Array.Empty<PoseLandmark>();
  }
}
