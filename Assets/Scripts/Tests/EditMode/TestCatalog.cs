using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace RehabLens.Core.Tests
{
  /// <summary>The shipped exercises: the real assets edited in the Inspector, not a copy.</summary>
  internal static class TestCatalog
  {
    public const string CatalogPath = "Assets/RehabLens/Exercises/ExerciseCatalog.asset";

    public static ExerciseCatalog Asset()
    {
      var catalog = AssetDatabase.LoadAssetAtPath<ExerciseCatalog>(CatalogPath);
      Assert.That(catalog, Is.Not.Null, $"{CatalogPath} is missing: run RehabLens > Exercises > Create Missing Exercise Assets (or the scene builder).");
      return catalog;
    }

    public static List<ExerciseDefinition> LoadAll(List<string> errors = null) => Asset().LoadAll(errors);

    public static ExerciseDefinition Get(string id) => LoadAll().First(e => e.Id == id);
  }

  /// <summary>Builds exercise configs in code for synthetic tests.</summary>
  internal static class TestConfigs
  {
    public static MetricConfig Angle(PoseLandmark a, PoseLandmark b, PoseLandmark c, MetricSide side = MetricSide.Left)
      => new MetricConfig { type = MetricType.Angle, joints = new[] { a, b, c }, side = side, space = MetricSpace.World };

    public static MetricConfig Knee(MetricSide side = MetricSide.Left) => Angle(PoseLandmark.LeftHip, PoseLandmark.LeftKnee, PoseLandmark.LeftAnkle, side);

    public static MetricConfig Hip(MetricSide side = MetricSide.Left) => Angle(PoseLandmark.LeftShoulder, PoseLandmark.LeftHip, PoseLandmark.LeftKnee, side);

    public static FormRule Rule(string id, MetricConfig metric, float min, float max, RulePhase phase, string cue, float duration, params PoseLandmark[] highlight)
      => new FormRule { id = id, metric = metric, min = min, max = max, phase = phase, cue = cue, minDurationSeconds = duration, highlight = highlight };

    /// <summary>Squat-like: left knee 155 → 100, target 3 reps, "Chest up" (hip ≥ 50) checked at the peak.</summary>
    public static ExerciseConfig SquatLike(RulePhase chestPhase = RulePhase.Peak, float chestDuration = 0.1f) => new ExerciseConfig
    {
      id = "t_squat", displayName = "T", order = 1, mode = ExerciseMode.Reps, framing = FramingMode.FullBody, instructions = "",
      primary = Knee(),
      rep = new RepSettings { restThreshold = 155, peakThreshold = 100, minRepSeconds = 0.5f, partialCue = "Go lower", partialFraction = 0.4f, targetReps = 3 },
      formRules = new[] { Rule("chest", Hip(), 50, 180, chestPhase, "Chest up", chestDuration, PoseLandmark.LeftShoulder, PoseLandmark.LeftHip) },
    };

    /// <summary>Hold: in position while the knee is straight; "Hips level" when the hip angle drops below 160.</summary>
    public static ExerciseConfig HoldLike() => new ExerciseConfig
    {
      id = "t_hold", displayName = "T", order = 1, mode = ExerciseMode.Hold, framing = FramingMode.FullBody, instructions = "",
      primary = Hip(),
      hold = new HoldSettings { targetSeconds = 60 },
      positionChecks = new[] { new RangeCheck { metric = Knee(), min = 150, max = 180 } },
      positionHint = "Straighten your legs",
      formRules = new[] { Rule("hips", Hip(), 160, 180, RulePhase.Any, "Hips level", 0f) },
    };

    /// <summary>Alternating legs: hip angle per side, 150 → 115.</summary>
    public static ExerciseConfig Alternating() => new ExerciseConfig
    {
      id = "t_alt", displayName = "T", order = 1, mode = ExerciseMode.Reps, framing = FramingMode.FullBody, instructions = "",
      primary = Hip(MetricSide.Average),
      rep = new RepSettings { restThreshold = 150, peakThreshold = 115, minRepSeconds = 0.25f, perSide = true, partialCue = "Higher", partialFraction = 0.45f, targetReps = 0 },
    };

    public static ExerciseDefinition Compile(ExerciseConfig config) => ExerciseDefinition.Compile(config);
  }
}
