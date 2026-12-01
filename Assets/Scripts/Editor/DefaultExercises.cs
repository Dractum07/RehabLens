using System.Collections.Generic;
using System.IO;
using System.Linq;
using RehabLens.Core;
using UnityEditor;
using UnityEngine;
using static RehabLens.Core.PoseLandmark;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   The default definitions of the 10 exercises, and the menu that turns them into
  ///   ExerciseDefinitionAssets (Assets/RehabLens/Exercises) plus the ExerciseCatalog. After that,
  ///   tune exercises in the Inspector. "Create Missing" never overwrites your edits; "Reset" does.
  ///   Starting thresholds follow the project brief and still need tuning from real recordings.
  /// </summary>
  public static class DefaultExercises
  {
    public const string Folder = "Assets/RehabLens/Exercises";
    public const string CatalogPath = Folder + "/ExerciseCatalog.asset";

    // A fault must persist this long before it's reported; peak-phase rules get less because the
    // bottom of a rep often lasts well under half a second.
    private const float Persist = 0.4f;
    private const float PersistPeak = 0.25f;
    private const string SideOnFloorHint = "Phone on the floor or a low shelf, side-on to you, about 2 m away.";

    [MenuItem("RehabLens/Exercises/Create Missing Exercise Assets")]
    public static void CreateMissingFromMenu() => EnsureAssets(overwrite: false);

    [MenuItem("RehabLens/Exercises/Reset All Exercises To Defaults")]
    private static void ResetFromMenu()
    {
      if (EditorUtility.DisplayDialog("Reset exercises?", "This overwrites every exercise asset with the default thresholds and cues. Your edits will be lost.", "Reset", "Cancel"))
      {
        EnsureAssets(overwrite: true);
      }
    }

    /// <summary>Creates any missing exercise assets and the catalog; returns the catalog.</summary>
    public static ExerciseCatalog EnsureAssets(bool overwrite)
    {
      Directory.CreateDirectory(Folder);
      var assets = new List<ExerciseDefinitionAsset>();
      foreach (var config in Create())
      {
        var path = $"{Folder}/{config.id}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<ExerciseDefinitionAsset>(path);
        if (asset == null)
        {
          asset = ScriptableObject.CreateInstance<ExerciseDefinitionAsset>();
          asset.config = config;
          AssetDatabase.CreateAsset(asset, path);
        }
        else if (overwrite)
        {
          asset.config = config;
          EditorUtility.SetDirty(asset);
        }
        assets.Add(asset);
      }

      var catalog = AssetDatabase.LoadAssetAtPath<ExerciseCatalog>(CatalogPath);
      if (catalog == null)
      {
        catalog = ScriptableObject.CreateInstance<ExerciseCatalog>();
        AssetDatabase.CreateAsset(catalog, CatalogPath);
      }
      foreach (var asset in assets.Where(a => !catalog.exercises.Contains(a)))
      {
        catalog.exercises.Add(asset);
      }
      EditorUtility.SetDirty(catalog);
      AssetDatabase.SaveAssets();
      Debug.Log($"[DefaultExercises] {catalog.exercises.Count} exercises in {CatalogPath} ({(overwrite ? "reset to defaults" : "missing ones created")})");
      return catalog;
    }

    public static List<ExerciseConfig> Create() => new List<ExerciseConfig>
    {
      new ExerciseConfig
      {
        id = "squat", displayName = "Squats", order = 1, mode = ExerciseMode.Reps, framing = FramingMode.FullBody, cameraView = CameraView.Front,
        cameraHint = "Phone at waist height, 2-3 m away, facing you or at 45 degrees.",
        instructions = "Feet shoulder-width apart. Squat until your thighs are parallel to the floor, then stand all the way up.",
        keyCues = new[] { "Thighs parallel to the floor", "Knees in line with your toes", "Chest up, back straight" },
        primary = Knee(MetricSide.Average),
        rep = Rep(165, 100, 0.8f, "Squat lower. Aim for thighs parallel to the floor.", 10),
        positionChecks = new[] { Check(TorsoUp(MetricSide.Average), 0, 60) },
        positionHint = "Stand facing the camera with your feet shoulder-width apart.",
        formRules = new[]
        {
          Rule("knees_caving", Ratio(LeftKnee, RightKnee, LeftAnkle, RightAnkle), 0.8f, 100, RulePhase.Moving,
            "Push your knees out, in line with your toes.", LeftKnee, RightKnee, LeftAnkle, RightAnkle),
          Rule("torso_lean", TorsoUp(MetricSide.Average), 0, 45, RulePhase.Moving, "Keep your chest up. Don't lean too far forward.", LeftShoulder, LeftHip),
        },
      },
      new ExerciseConfig
      {
        id = "pushup", displayName = "Push-ups", order = 2, mode = ExerciseMode.Reps, framing = FramingMode.Lying, cameraView = CameraView.Side,
        cameraHint = SideOnFloorHint,
        instructions = "High plank, hands under your shoulders. Lower your chest towards the floor, then push back up.",
        keyCues = new[] { "Straight line from head to heels", "Chest close to the floor", "Hands under your shoulders" },
        primary = Elbow(MetricSide.MostVisible),
        rep = Rep(160, 90, 0.8f, "Go lower. Bring your chest closer to the floor.", 10),
        positionChecks = new[] { Check(BodyFlat(MetricSide.MostVisible), 50, 130) },
        positionHint = "Get into a high plank, side-on to the camera.",
        formRules = new[]
        {
          // ±0.09 of the shoulder-ankle length is about a 160° body line.
          Rule("hips_sagging", HipLine(MetricSide.MostVisible), -0.09f, 100, RulePhase.Any, "Lift your hips into a straight line.", LeftShoulder, LeftHip, LeftAnkle),
          Rule("hips_piking", HipLine(MetricSide.MostVisible), -100, 0.09f, RulePhase.Any, "Lower your hips into a straight line.", LeftShoulder, LeftHip, LeftAnkle),
        },
      },
      new ExerciseConfig
      {
        id = "lunge", displayName = "Lunges", order = 3, mode = ExerciseMode.Reps, framing = FramingMode.FullBody, cameraView = CameraView.Side,
        cameraHint = "Phone at waist height, 2-3 m away, side-on to you.",
        instructions = "Stand tall. Step forward and lower until your front knee is bent to about 90 degrees, then push back up. Alternate legs.",
        keyCues = new[] { "Front knee at about 90°", "Knee behind your toes", "Torso upright" },
        primary = Knee(MetricSide.Min),
        rep = Rep(160, 100, 0.8f, "Go lower. Bend your front knee to about 90 degrees.", 10),
        positionChecks = new[] { Check(TorsoUp(MetricSide.Average), 0, 45) },
        positionHint = "Stand tall, side-on to the camera.",
        formRules = new[]
        {
          Rule("knee_past_toes", Ahead(LeftHeel, LeftFootIndex, LeftKnee, MetricSide.Max), -100, 0.25f, RulePhase.Peak,
            "Keep your front knee behind your toes.", LeftKnee, LeftAnkle),
          Rule("torso_lean", TorsoUp(MetricSide.Average), 0, 25, RulePhase.Moving, "Keep your torso upright.", LeftShoulder, LeftHip),
        },
      },
      new ExerciseConfig
      {
        id = "plank", displayName = "Plank", order = 4, mode = ExerciseMode.Hold, framing = FramingMode.Lying, cameraView = CameraView.Side,
        cameraHint = SideOnFloorHint,
        instructions = "Forearm or high plank. Hold a straight line from your shoulders to your ankles. The timer only runs while your form is good.",
        keyCues = new[] { "Straight line shoulders to ankles", "Don't let your hips sag", "Don't pike your hips up" },
        primary = Angle(LeftShoulder, LeftHip, LeftAnkle, MetricSide.MostVisible),
        hold = new HoldSettings { targetSeconds = 30 },
        positionChecks = new[] { Check(BodyFlat(MetricSide.MostVisible), 50, 130), Check(Shoulder(MetricSide.MostVisible), 45, 135) },
        positionHint = "Get into a forearm or high plank, side-on to the camera.",
        formRules = new[]
        {
          // ±0.066 of the shoulder-ankle length is about a 165° body line.
          Rule("hips_sagging", HipLine(MetricSide.MostVisible), -0.066f, 100, RulePhase.Any, "Your hips are sagging. Lift them into a straight line.", LeftShoulder, LeftHip, LeftAnkle),
          Rule("hips_piking", HipLine(MetricSide.MostVisible), -100, 0.066f, RulePhase.Any, "Your hips are too high. Lower them into a straight line.", LeftShoulder, LeftHip, LeftAnkle),
        },
      },
      new ExerciseConfig
      {
        id = "bicep_curl", displayName = "Bicep Curls", order = 5, mode = ExerciseMode.Reps, framing = FramingMode.UpperBody, cameraView = CameraView.Front,
        cameraHint = "Phone at chest height, about 1.5-2 m away, facing you.",
        instructions = "Stand tall, arms by your sides. Curl your hands up to your shoulders, then lower them all the way down. One or both arms.",
        keyCues = new[] { "Elbows pinned to your sides", "Full range: down and up", "Keep your body still" },
        primary = Elbow(MetricSide.Min),
        rep = Rep(150, 50, 0.8f, "Curl all the way up to your shoulder.", 10, partialFraction: 0.45f),
        positionChecks = new[] { Check(TorsoUp(MetricSide.Average), 0, 30) },
        positionHint = "Stand upright facing the camera, arms by your sides.",
        formRules = new[]
        {
          Rule("elbow_drift", Shoulder(MetricSide.Max), 0, 35, RulePhase.Moving, "Keep your elbows pinned to your sides.", LeftShoulder, LeftElbow),
          Rule("shoulder_swing", TorsoUp(MetricSide.Average), 0, 15, RulePhase.Any, "Don't swing. Keep your body still.", LeftShoulder, LeftHip),
        },
      },
      new ExerciseConfig
      {
        id = "shoulder_press", displayName = "Shoulder Press", order = 6, mode = ExerciseMode.Reps, framing = FramingMode.UpperBody, cameraView = CameraView.Front,
        cameraHint = "Phone at chest height, about 1.5-2 m away, facing you.",
        instructions = "Hands at shoulder height, elbows bent. Press straight up until your arms are straight above your head, then lower back down.",
        keyCues = new[] { "Start with hands at shoulder height", "Press until arms are straight overhead", "Brace your core, don't arch" },
        primary = Elbow(MetricSide.Average),
        // Bottom: elbows ~90° with hands near shoulder height (not hanging). Top: elbows straight AND
        // wrists above the head, so lowering the arms isn't counted as a press.
        rep = Rep(100, 160, 0.8f, "Press all the way up until your arms are straight.", 10,
          peakChecks: new[]
          {
            Check(Height(LeftShoulder, LeftWrist, MetricSide.Min), 0, 100), // engaged: hands above the shoulders
            Check(Height(Nose, LeftWrist, MetricSide.Min), 0, 100, "Press all the way up, above your head."),
          },
          restChecks: new[] { Check(Height(LeftShoulder, LeftWrist, MetricSide.Average), -0.35f, 100) }),
        positionChecks = new[] { Check(TorsoUp(MetricSide.Average), 0, 30) },
        positionHint = "Stand or sit upright facing the camera, hands at shoulder height.",
        formRules = new[]
        {
          Rule("back_arch", TorsoUp(MetricSide.Average), 0, 20, RulePhase.Any, "Don't arch your back. Brace your core.", LeftShoulder, LeftHip),
        },
      },
      new ExerciseConfig
      {
        id = "jumping_jack", displayName = "Jumping Jacks", order = 7, mode = ExerciseMode.Reps, framing = FramingMode.FullBody, cameraView = CameraView.Front,
        cameraHint = "Phone at waist height, 2.5-3 m away, facing you or at 45 degrees.",
        instructions = "Feet together, arms down. Jump your feet wide and raise your arms overhead, then jump back. One rep per full open-and-close.",
        keyCues = new[] { "Hands meet above your head", "Feet wider than your shoulders", "Land softly, feet together" },
        primary = Shoulder(MetricSide.Average),
        // Open = arms up, wrists above the head, feet wider than 1.5× shoulder width.
        // Closed = arms down and feet back together.
        rep = Rep(50, 140, 0.4f, "Raise your arms all the way overhead.", 20,
          peakChecks: new[]
          {
            Check(Height(Nose, LeftWrist, MetricSide.Min), 0, 100, "Raise your hands above your head."),
            Check(FeetWidth(), 1.5f, 100, "Jump your feet wider."),
          },
          restChecks: new[] { Check(FeetWidth(), 0, 1.1f) }),
        positionChecks = new[] { Check(TorsoUp(MetricSide.Average), 0, 30) },
        positionHint = "Stand facing the camera, feet together, arms by your sides.",
        formRules = new FormRule[0],
      },
      new ExerciseConfig
      {
        id = "situp", displayName = "Sit-ups", order = 8, mode = ExerciseMode.Reps, framing = FramingMode.Lying, cameraView = CameraView.Side,
        cameraHint = "Phone on the floor, side-on to you, about 2 m away.",
        instructions = "Lie on your back, knees bent, feet flat. Sit up until your chest is close to your knees, then lower back down.",
        keyCues = new[] { "Knees bent, feet flat", "Chest towards your knees", "Lower back down with control" },
        primary = Hip(MetricSide.MostVisible),
        rep = Rep(120, 70, 1.0f, "Sit up all the way. Bring your chest towards your knees.", 10),
        positionChecks = new[] { Check(Incl(LeftHip, LeftKnee, MetricSide.MostVisible), 0, 75) },
        positionHint = "Lie on your back side-on to the camera, knees bent, feet flat.",
        formRules = new[]
        {
          Rule("knees_bent", Knee(MetricSide.MostVisible), 30, 120, RulePhase.Any, "Keep your knees bent.", LeftHip, LeftKnee, LeftAnkle),
        },
      },
      new ExerciseConfig
      {
        id = "mountain_climber", displayName = "Mountain Climbers", order = 9, mode = ExerciseMode.Reps, framing = FramingMode.Lying, cameraView = CameraView.Side,
        cameraHint = SideOnFloorHint,
        instructions = "High plank. Drive one knee towards your chest, then switch legs. Each knee drive counts as one rep.",
        keyCues = new[] { "Hands under your shoulders", "Knee towards your chest", "Hips level with your shoulders" },
        primary = Hip(MetricSide.Average),
        rep = Rep(140, 90, 0.25f, "Drive your knee further towards your chest.", 20, perSide: true, partialFraction: 0.45f),
        positionChecks = new[] { Check(Incl(LeftShoulder, LeftHip, MetricSide.MostVisible), 55, 135) },
        positionHint = "Get into a high plank, side-on to the camera.",
        formRules = new[]
        {
          Rule("arms_straight", Elbow(MetricSide.MostVisible), 140, 180, RulePhase.Any, "Keep your arms straight under your shoulders."),
          Rule("hips_high", Incl(LeftShoulder, LeftHip, MetricSide.MostVisible), 65, 125, RulePhase.Any, "Keep your hips down, level with your shoulders.", LeftShoulder, LeftHip),
        },
      },
      new ExerciseConfig
      {
        id = "high_knees", displayName = "High Knees", order = 10, mode = ExerciseMode.Reps, framing = FramingMode.FullBody, cameraView = CameraView.Front,
        cameraHint = "Phone at waist height, 2.5-3 m away, facing you.",
        instructions = "Jog on the spot, lifting each knee up to hip height. Each knee lift counts as one rep.",
        keyCues = new[] { "Knees up to hip height", "Stay tall", "Quick, light steps" },
        // Knee height above the hip, in torso lengths: standing is about -0.85, hip height is 0.
        primary = Height(LeftHip, LeftKnee, MetricSide.Average),
        rep = Rep(-0.55f, -0.05f, 0.25f, "Lift your knees higher, up to hip height.", 20, perSide: true, partialFraction: 0.45f),
        positionChecks = new[] { Check(TorsoUp(MetricSide.Average), 0, 35) },
        positionHint = "Stand upright facing the camera.",
        formRules = new[]
        {
          Rule("stay_tall", TorsoUp(MetricSide.Average), 0, 20, RulePhase.Any, "Stay tall. Don't lean back.", LeftShoulder, LeftHip),
        },
      },
    };

    // ---- builders ----------------------------------------------------------------------------

    private static MetricConfig Metric(MetricType type, MetricSide side, MetricSpace space, params PoseLandmark[] joints)
      => new MetricConfig { type = type, joints = joints, side = side, space = space };

    private static MetricConfig Angle(PoseLandmark a, PoseLandmark b, PoseLandmark c, MetricSide side) => Metric(MetricType.Angle, side, MetricSpace.World, a, b, c);
    private static MetricConfig Incl(PoseLandmark a, PoseLandmark b, MetricSide side) => Metric(MetricType.Inclination, side, MetricSpace.Image, a, b);
    private static MetricConfig Ratio(PoseLandmark a, PoseLandmark b, PoseLandmark c, PoseLandmark d) => Metric(MetricType.DistanceRatio, MetricSide.Fixed, MetricSpace.World, a, b, c, d);
    private static MetricConfig HipLine(MetricSide side) => Metric(MetricType.SignedOffset, side, MetricSpace.Image, LeftShoulder, LeftHip, LeftAnkle);
    private static MetricConfig Height(PoseLandmark a, PoseLandmark b, MetricSide side) => Metric(MetricType.VerticalOffset, side, MetricSpace.Image, a, b);
    private static MetricConfig Ahead(PoseLandmark heel, PoseLandmark toe, PoseLandmark knee, MetricSide side) => Metric(MetricType.AheadOffset, side, MetricSpace.Image, heel, toe, knee);

    private static MetricConfig Knee(MetricSide side) => Angle(LeftHip, LeftKnee, LeftAnkle, side);
    private static MetricConfig Hip(MetricSide side) => Angle(LeftShoulder, LeftHip, LeftKnee, side);
    private static MetricConfig Elbow(MetricSide side) => Angle(LeftShoulder, LeftElbow, LeftWrist, side);
    private static MetricConfig Shoulder(MetricSide side) => Angle(LeftHip, LeftShoulder, LeftElbow, side);
    /// <summary>0° = torso upright.</summary>
    private static MetricConfig TorsoUp(MetricSide side) => Incl(LeftHip, LeftShoulder, side);
    /// <summary>~90° = body horizontal.</summary>
    private static MetricConfig BodyFlat(MetricSide side) => Incl(LeftShoulder, LeftAnkle, side);
    /// <summary>Ankle gap / shoulder width.</summary>
    private static MetricConfig FeetWidth() => Ratio(LeftAnkle, RightAnkle, LeftShoulder, RightShoulder);

    private static RangeCheck Check(MetricConfig metric, float min, float max, string cue = "")
      => new RangeCheck { metric = metric, min = min, max = max, cue = cue };

    private static RepSettings Rep(float rest, float peak, float minSeconds, string partialCue, int target, bool perSide = false,
      float partialFraction = 0.4f, RangeCheck[] peakChecks = null, RangeCheck[] restChecks = null)
      => new RepSettings
      {
        restThreshold = rest, peakThreshold = peak, minRepSeconds = minSeconds, perSide = perSide, partialCue = partialCue,
        partialFraction = partialFraction, targetReps = target, peakChecks = peakChecks ?? new RangeCheck[0], restChecks = restChecks ?? new RangeCheck[0],
      };

    private static FormRule Rule(string id, MetricConfig metric, float min, float max, RulePhase phase, string cue, params PoseLandmark[] highlight)
      => new FormRule
      {
        id = id, metric = metric, min = min, max = max, phase = phase, cue = cue,
        minDurationSeconds = phase == RulePhase.Peak ? PersistPeak : Persist, highlight = highlight,
      };
  }
}
