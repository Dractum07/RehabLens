using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RehabLens.Core
{
  public enum ExerciseMode { Reps, Hold }
  public enum FramingMode { FullBody, UpperBody, Lying }
  public enum CameraView { Any, Front, Side }
  public enum MetricType { Angle, DistanceRatio, Inclination, SignedOffset, VerticalOffset, AheadOffset }
  public enum MetricSide { Left, Right, Average, Min, Max, MostVisible, Fixed }
  public enum MetricSpace { World, Image }
  public enum RulePhase { Any, Rest, Moving, Peak }

  /// <summary>A validated metric: which joints, which side(s), how they're combined.</summary>
  public sealed class Metric
  {
    public MetricType Type { get; }
    public MetricSide Side { get; }
    public MetricSpace Space { get; }
    /// <summary>The joints as written in the config (left side unless Side is Right or Fixed).</summary>
    public PoseLandmark[] Joints { get; }
    /// <summary>The same joints on the opposite side.</summary>
    public PoseLandmark[] MirroredJoints { get; }

    public Metric(MetricType type, MetricSide side, MetricSpace space, PoseLandmark[] joints)
    {
      Type = type;
      Side = side;
      Space = space;
      Joints = joints;
      MirroredJoints = joints.Select(PoseLandmarks.Mirror).ToArray();
    }

    public bool UsesBothSides => Side != MetricSide.Left && Side != MetricSide.Right && Side != MetricSide.Fixed;

    /// <summary>Joints for one side: Left/Right as named, Fixed = as written.</summary>
    public PoseLandmark[] JointsFor(bool rightSide)
    {
      if (Side == MetricSide.Fixed)
      {
        return Joints;
      }
      if (Side == MetricSide.Right)
      {
        // Authored as left-side names and mirrored, same as every other side mode.
        return MirroredJoints;
      }
      return rightSide ? MirroredJoints : Joints;
    }

    /// <summary>Every landmark this metric can read, across both sides where applicable.</summary>
    public IEnumerable<PoseLandmark> AllJoints =>
      UsesBothSides ? Joints.Concat(MirroredJoints).Distinct() : (IEnumerable<PoseLandmark>)JointsFor(Side == MetricSide.Right);

    /// <summary>Line segments that visualise this metric (for the AR overlay).</summary>
    public IEnumerable<(PoseLandmark, PoseLandmark)> Segments
    {
      get
      {
        var sides = UsesBothSides ? new[] { false, true } : new[] { Side == MetricSide.Right };
        foreach (var right in sides)
        {
          var j = JointsFor(right);
          switch (Type)
          {
            case MetricType.Angle:
              yield return (j[0], j[1]);
              yield return (j[1], j[2]);
              break;
            case MetricType.Inclination:
            case MetricType.VerticalOffset:
              yield return (j[0], j[1]);
              break;
            case MetricType.DistanceRatio:
              yield return (j[0], j[1]);
              yield return (j[2], j[3]);
              break;
            case MetricType.SignedOffset:
            case MetricType.AheadOffset:
              yield return (j[0], j[1]);
              yield return (j[1], j[2]);
              break;
          }
        }
      }
    }

    public static int JointCountFor(MetricType type)
    {
      switch (type)
      {
        case MetricType.Angle: return 3;
        case MetricType.Inclination: return 2;
        case MetricType.DistanceRatio: return 4;
        case MetricType.SignedOffset: return 3;
        case MetricType.VerticalOffset: return 2;
        case MetricType.AheadOffset: return 3;
        default: throw new ArgumentOutOfRangeException(nameof(type));
      }
    }
  }

  public sealed class RangeRequirement
  {
    public Metric Metric { get; }
    public float Min { get; }
    public float Max { get; }

    /// <summary>Optional cue for when this check fails (rep peak checks).</summary>
    public string Cue { get; }

    public RangeRequirement(Metric metric, float min, float max, string cue = null)
    {
      Metric = metric;
      Min = min;
      Max = max;
      Cue = cue ?? "";
    }

    public bool Contains(float value) => value >= Min && value <= Max;
  }

  public sealed class FormRuleDefinition
  {
    public string Id { get; }
    public RangeRequirement Range { get; }
    public RulePhase Phase { get; }
    public string Cue { get; }
    public float MinDurationSeconds { get; }
    public PoseLandmark[] Highlight { get; }

    public FormRuleDefinition(string id, RangeRequirement range, RulePhase phase, string cue, float minDurationSeconds, PoseLandmark[] highlight)
    {
      Id = id;
      Range = range;
      Phase = phase;
      Cue = cue;
      MinDurationSeconds = minDurationSeconds;
      Highlight = highlight;
    }
  }

  /// <summary>
  ///   A validated, ready-to-run exercise built from an <see cref="ExerciseConfig" /> (edited in an
  ///   ExerciseDefinitionAsset). Compile throws <see cref="FormatException" /> naming the offending
  ///   field, so a bad edit fails loudly (Inspector warning and EditMode tests) rather than silently
  ///   never counting reps.
  /// </summary>
  public sealed class ExerciseDefinition
  {
    public string Id { get; private set; }
    public string DisplayName { get; private set; }
    public int Order { get; private set; }
    public ExerciseMode Mode { get; private set; }
    public FramingMode Framing { get; private set; }
    public CameraView View { get; private set; }
    public string CameraHint { get; private set; }
    public string Instructions { get; private set; }
    public IReadOnlyList<string> KeyCues { get; private set; } = Array.Empty<string>();
    public Metric Primary { get; private set; }

    public float RestThreshold { get; private set; }
    public float PeakThreshold { get; private set; }
    public float MinRepSeconds { get; private set; }
    public bool PerSide { get; private set; }
    public string PartialCue { get; private set; }
    public float PartialFraction { get; private set; }
    public int TargetReps { get; private set; }
    /// <summary>All must pass for the peak to count; see RepSettings.peakChecks.</summary>
    public IReadOnlyList<RangeRequirement> PeakChecks { get; private set; } = Array.Empty<RangeRequirement>();
    /// <summary>All must pass to be back at the start position; see RepSettings.restChecks.</summary>
    public IReadOnlyList<RangeRequirement> RestChecks { get; private set; } = Array.Empty<RangeRequirement>();

    public float TargetHoldSeconds { get; private set; }

    public IReadOnlyList<RangeRequirement> PositionChecks { get; private set; }
    public string PositionHint { get; private set; }
    public IReadOnlyList<FormRuleDefinition> FormRules { get; private set; }

    /// <summary>Distinct overlay segments for the primary metric and every form rule.</summary>
    public IReadOnlyList<(PoseLandmark, PoseLandmark)> Segments { get; private set; }

    public static ExerciseDefinition Compile(ExerciseConfig c)
    {
      var where = string.IsNullOrEmpty(c.id) ? "(no id)" : c.id;
      Require(!string.IsNullOrWhiteSpace(c.id), where, "id is required");
      Require(!string.IsNullOrWhiteSpace(c.displayName), where, "displayName is required");

      var def = new ExerciseDefinition
      {
        Id = c.id,
        DisplayName = c.displayName,
        Order = c.order,
        Mode = Defined(c.mode, where, "mode"),
        Framing = Defined(c.framing, where, "framing"),
        View = Defined(c.cameraView, where, "cameraView"),
        CameraHint = c.cameraHint ?? "",
        Instructions = c.instructions ?? "",
        KeyCues = (c.keyCues ?? Array.Empty<string>()).Where(k => !string.IsNullOrWhiteSpace(k)).ToArray(),
        PositionHint = string.IsNullOrWhiteSpace(c.positionHint) ? "Get into the starting position" : c.positionHint,
      };

      Require(c.primary != null, where, "primary metric is required");
      def.Primary = CompileMetric(c.primary, where, "primary");

      if (def.Mode == ExerciseMode.Reps)
      {
        Require(c.rep != null, where, "rep settings are required in Reps mode");
        Require(!Mathf.Approximately(c.rep.restThreshold, c.rep.peakThreshold), where, "rep.restThreshold and rep.peakThreshold must differ");
        Require(c.rep.minRepSeconds >= 0f, where, "rep.minRepSeconds must be >= 0");
        Require(c.rep.partialFraction > 0f && c.rep.partialFraction < 1f, where, "rep.partialFraction must be between 0 and 1");
        Require(c.rep.targetReps >= 0, where, "rep.targetReps must be >= 0");
        Require(!c.rep.perSide || def.Primary.UsesBothSides, where, "rep.perSide needs a primary metric that uses both sides");
        def.RestThreshold = c.rep.restThreshold;
        def.PeakThreshold = c.rep.peakThreshold;
        def.MinRepSeconds = c.rep.minRepSeconds;
        def.PerSide = c.rep.perSide;
        def.PartialCue = c.rep.partialCue ?? "";
        def.PartialFraction = c.rep.partialFraction;
        def.TargetReps = c.rep.targetReps;
        def.PeakChecks = CompileChecks(c.rep.peakChecks, where, "rep.peakChecks");
        def.RestChecks = CompileChecks(c.rep.restChecks, where, "rep.restChecks");
      }
      else
      {
        Require(c.hold != null, where, "hold settings are required in Hold mode");
        Require(c.hold.targetSeconds >= 0f, where, "hold.targetSeconds must be >= 0");
        Require(c.positionChecks != null && c.positionChecks.Length > 0, where, "Hold mode needs positionChecks to know when the hold is happening");
        def.TargetHoldSeconds = c.hold.targetSeconds;
      }

      def.PositionChecks = CompileChecks(c.positionChecks, where, "positionChecks");

      var rules = new List<FormRuleDefinition>();
      var ruleIds = new HashSet<string>();
      for (var i = 0; i < (c.formRules?.Length ?? 0); i++)
      {
        var rule = c.formRules[i];
        var path = $"formRules[{i}]";
        Require(rule != null && !string.IsNullOrWhiteSpace(rule.id), where, $"{path}.id is required");
        Require(ruleIds.Add(rule.id), where, $"{path}: duplicate rule id '{rule.id}'");
        Require(rule.metric != null, where, $"{path}.metric is required");
        Require(rule.min <= rule.max, where, $"{path}: min must be <= max");
        Require(!string.IsNullOrWhiteSpace(rule.cue), where, $"{path}.cue is required");
        Require(rule.minDurationSeconds >= 0f, where, $"{path}.minDurationSeconds must be >= 0");
        var metric = CompileMetric(rule.metric, where, $"{path}.metric");
        var phase = Defined(rule.phase, where, $"{path}.phase");
        Require(def.Mode == ExerciseMode.Reps || phase == RulePhase.Any, where, $"{path}: Hold-mode rules must use phase Any");

        PoseLandmark[] highlight;
        if (rule.highlight == null || rule.highlight.Length == 0)
        {
          highlight = metric.AllJoints.ToArray();
        }
        else
        {
          var named = rule.highlight.Select(n => Defined(n, where, $"{path}.highlight")).Distinct().ToArray();
          // Highlights are authored with left-side names, like the metric's joints.
          highlight = metric.UsesBothSides ? named.Concat(named.Select(PoseLandmarks.Mirror)).Distinct().ToArray()
            : metric.Side == MetricSide.Right ? named.Select(PoseLandmarks.Mirror).ToArray()
            : named;
        }
        rules.Add(new FormRuleDefinition(rule.id, new RangeRequirement(metric, rule.min, rule.max), phase, rule.cue, rule.minDurationSeconds, highlight));
      }
      def.FormRules = rules;

      def.Segments = def.Primary.Segments
        .Concat(rules.SelectMany(r => r.Range.Metric.Segments))
        .Select(s => (int)s.Item1 < (int)s.Item2 ? s : (s.Item2, s.Item1))
        .Distinct()
        .ToList();

      return def;
    }

    private static List<RangeRequirement> CompileChecks(RangeCheck[] source, string where, string name)
    {
      var checks = new List<RangeRequirement>();
      for (var i = 0; i < (source?.Length ?? 0); i++)
      {
        var check = source[i];
        var path = $"{name}[{i}]";
        Require(check?.metric != null, where, $"{path}.metric is required");
        Require(check.min <= check.max, where, $"{path}: min must be <= max");
        checks.Add(new RangeRequirement(CompileMetric(check.metric, where, $"{path}.metric"), check.min, check.max, check.cue));
      }
      return checks;
    }

    private static Metric CompileMetric(MetricConfig m, string where, string path)
    {
      var type = Defined(m.type, where, $"{path}.type");
      var side = Defined(m.side, where, $"{path}.side");
      // The 2D posture metrics are always measured in the upright screen view.
      var upright2D = type == MetricType.Inclination || type == MetricType.SignedOffset || type == MetricType.VerticalOffset || type == MetricType.AheadOffset;
      var space = upright2D ? MetricSpace.Image : Defined(m.space, where, $"{path}.space");
      var expected = Metric.JointCountFor(type);
      Require(m.joints != null && m.joints.Length == expected, where, $"{path}.joints must list exactly {expected} landmarks for {type}");
      var joints = m.joints.Select(n => Defined(n, where, $"{path}.joints")).ToArray();
      Require(joints.Distinct().Count() == joints.Length || type == MetricType.DistanceRatio, where, $"{path}.joints must be distinct");
      return new Metric(type, side, space, joints);
    }

    private static T Defined<T>(T value, string where, string path) where T : struct, Enum
    {
      if (!Enum.IsDefined(typeof(T), value))
      {
        throw new FormatException($"[{where}] {path}: '{value}' is not one of {string.Join(", ", Enum.GetNames(typeof(T)))}");
      }
      return value;
    }

    private static void Require(bool condition, string where, string message)
    {
      if (!condition)
      {
        throw new FormatException($"[{where}] {message}");
      }
    }
  }
}
