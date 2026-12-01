using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>Computes a <see cref="Metric" />'s value from a <see cref="PoseFrame" />.</summary>
  public static class MetricEvaluator
  {
    /// <summary>Landmarks below this MediaPipe visibility score are treated as unreliable.</summary>
    public const float MinVisibility = 0.5f;

    /// <summary>
    ///   Evaluates the metric, combining sides per <see cref="Metric.Side" />. For Average/Min/Max,
    ///   if only one side is visible enough that side is used alone. False if nothing usable.
    /// </summary>
    public static bool TryEvaluate(Metric metric, PoseFrame frame, out float value)
    {
      value = float.NaN;
      if (!frame.HasPose)
      {
        return false;
      }

      switch (metric.Side)
      {
        case MetricSide.Left:
        case MetricSide.Fixed:
          return TryEvaluateSide(metric, frame, false, out value, out _);
        case MetricSide.Right:
          return TryEvaluateSide(metric, frame, true, out value, out _);
      }

      var leftOk = TryEvaluateSide(metric, frame, false, out var left, out var leftVisibility);
      var rightOk = TryEvaluateSide(metric, frame, true, out var right, out var rightVisibility);

      if (metric.Side == MetricSide.MostVisible)
      {
        if (leftOk && (!rightOk || leftVisibility >= rightVisibility))
        {
          value = left;
          return true;
        }
        if (rightOk)
        {
          value = right;
          return true;
        }
        return false;
      }

      if (leftOk && rightOk)
      {
        switch (metric.Side)
        {
          case MetricSide.Min:
            value = Mathf.Min(left, right);
            break;
          case MetricSide.Max:
            value = Mathf.Max(left, right);
            break;
          default:
            value = (left + right) * 0.5f;
            break;
        }
        return true;
      }
      if (leftOk || rightOk)
      {
        value = leftOk ? left : right;
        return true;
      }
      return false;
    }

    /// <summary>
    ///   Evaluates one side only (the joints as written, or mirrored when <paramref name="rightSide" />).
    ///   <paramref name="visibility" /> is the lowest visibility among the joints used.
    /// </summary>
    public static bool TryEvaluateSide(Metric metric, PoseFrame frame, bool rightSide, out float value, out float visibility)
    {
      value = float.NaN;
      var joints = metric.JointsFor(rightSide);
      visibility = 1f;
      foreach (var joint in joints)
      {
        visibility = Mathf.Min(visibility, frame.Visibility[(int)joint]);
      }
      if (!frame.HasPose || visibility < MinVisibility)
      {
        return false;
      }

      switch (metric.Type)
      {
        case MetricType.Angle:
          value = PoseMath.JointAngle(Point(metric, frame, joints[0]), Point(metric, frame, joints[1]), Point(metric, frame, joints[2]));
          break;
        case MetricType.DistanceRatio:
          value = PoseMath.DistanceRatio(Point(metric, frame, joints[0]), Point(metric, frame, joints[1]),
            Point(metric, frame, joints[2]), Point(metric, frame, joints[3]));
          break;
        case MetricType.Inclination:
          value = PoseMath.InclinationFromUp(frame.Upright(joints[0]), frame.Upright(joints[1]));
          break;
        case MetricType.SignedOffset:
          value = PoseMath.SignedOffsetFromLine(frame.Upright(joints[0]), frame.Upright(joints[1]), frame.Upright(joints[2]));
          break;
        case MetricType.VerticalOffset:
          var torso = TorsoLength(frame);
          value = torso > 1e-4f ? (frame.Upright(joints[1]).y - frame.Upright(joints[0]).y) / torso : float.NaN;
          break;
        case MetricType.AheadOffset:
          value = PoseMath.AheadOffset(frame.Upright(joints[0]), frame.Upright(joints[1]), frame.Upright(joints[2]), 0.05f * TorsoLength(frame));
          break;
      }
      return !float.IsNaN(value);
    }

    /// <summary>Mid-shoulder to mid-hip distance in the upright 2D view: the scale for VerticalOffset.</summary>
    public static float TorsoLength(PoseFrame frame)
    {
      var shoulders = (frame.Upright(PoseLandmark.LeftShoulder) + frame.Upright(PoseLandmark.RightShoulder)) * 0.5f;
      var hips = (frame.Upright(PoseLandmark.LeftHip) + frame.Upright(PoseLandmark.RightHip)) * 0.5f;
      return Vector2.Distance(shoulders, hips);
    }

    private static Vector3 Point(Metric metric, PoseFrame frame, PoseLandmark landmark)
      => metric.Space == MetricSpace.World ? frame.World[(int)landmark] : (Vector3)frame.ImagePixels(landmark);
  }
}
