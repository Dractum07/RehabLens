using UnityEngine;

namespace RehabLens.Core
{
  public enum FramingIssue
  {
    None,
    NoPerson,
    NotFullyVisible,
    OutOfFrame,
    TooFar,
    TooClose,
    TurnSideOn,
    FaceCamera,
    NotInPosition,
  }

  public readonly struct FramingResult
  {
    public readonly bool Ok;
    public readonly FramingIssue Issue;
    public readonly string Message;
    /// <summary>Body size as a fraction of the visible frame (height, or width when lying); for debugging.</summary>
    public readonly float BodyFraction;

    public FramingResult(FramingIssue issue, string message, float bodyFraction = 0f)
    {
      Ok = issue == FramingIssue.None;
      Issue = issue;
      Message = message;
      BodyFraction = bodyFraction;
    }
  }

  /// <summary>
  ///   The pre-exercise "Getting ready" check. Measured against what is actually visible on screen
  ///   (the preview is cropped to fill it), using the overlay's screen projection when available:
  ///   - the landmarks the exercise needs are visible (visibility ≥ 0.6) and inside the view,
  ///   - the body fills a sensible share of the frame: standing 50-90% of the height, lying
  ///     (floor exercises, checked once in position) 50-95% of the width, upper body 30-85%,
  ///   - the camera view matches the exercise: side-on, or facing the camera.
  ///   MediaPipe still predicts landmarks that are out of frame (coordinates outside 0..1), which is
  ///   what makes "step back" detectable.
  /// </summary>
  public static class FramingCheck
  {
    public const float MinVisibility = 0.6f;
    private const float EdgeMargin = 0.02f;
    // shoulder width / torso length: ~0.7+ facing the camera, ~0.5 at 45°, under ~0.3 side-on.
    private const float SideOnMaxRatio = 0.4f;
    private const float FacingMinRatio = 0.35f;

    private static readonly PoseLandmark[] Standing =
      { PoseLandmark.Nose, PoseLandmark.LeftShoulder, PoseLandmark.LeftHip, PoseLandmark.LeftKnee, PoseLandmark.LeftAnkle };
    private static readonly PoseLandmark[] Upper =
      { PoseLandmark.Nose, PoseLandmark.LeftShoulder, PoseLandmark.LeftElbow, PoseLandmark.LeftWrist, PoseLandmark.LeftHip };
    private static readonly PoseLandmark[] Lying =
      { PoseLandmark.LeftShoulder, PoseLandmark.LeftHip, PoseLandmark.LeftKnee, PoseLandmark.LeftAnkle };

    /// <param name="viewport">Visible area in the same units as frame.Screen (pixels); ignored without a screen projection.</param>
    public static FramingResult Evaluate(PoseFrame frame, FramingMode mode, CameraView view, Vector2 viewport)
    {
      if (frame == null || !frame.HasPose)
      {
        return new FramingResult(FramingIssue.NoPerson, "Step into view. The camera can't see you yet.");
      }

      var required = mode == FramingMode.UpperBody ? Upper : mode == FramingMode.Lying ? Lying : Standing;
      var sideOn = view == CameraView.Side;

      // Visibility: paired landmarks need both sides when facing the camera, the nearer side when side-on.
      foreach (var landmark in required)
      {
        var visibility = frame.Visibility[(int)landmark];
        if (landmark != PoseLandmark.Nose)
        {
          var other = frame.Visibility[(int)PoseLandmarks.Mirror(landmark)];
          visibility = sideOn || view == CameraView.Any ? Mathf.Max(visibility, other) : Mathf.Min(visibility, other);
        }
        if (visibility < MinVisibility)
        {
          return new FramingResult(FramingIssue.NotFullyVisible, "Show your full body to the camera, in good light.");
        }
      }

      var min = new Vector2(float.MaxValue, float.MaxValue);
      var max = new Vector2(float.MinValue, float.MinValue);
      var outside = false;
      foreach (var landmark in required)
      {
        var sides = landmark == PoseLandmark.Nose ? 1 : 2;
        for (var k = 0; k < sides; k++)
        {
          var l = k == 0 ? landmark : PoseLandmarks.Mirror(landmark);
          if (sideOn && frame.Visibility[(int)l] < MinVisibility)
          {
            continue; // the far side is often occluded side-on; don't require it to be in view
          }
          var p = ViewportPosition(frame, l, viewport);
          min = Vector2.Min(min, p);
          max = Vector2.Max(max, p);
          outside |= p.x < EdgeMargin || p.x > 1f - EdgeMargin || p.y < EdgeMargin || p.y > 1f - EdgeMargin;
        }
      }

      // Approximate the whole body from the landmarks: add the head above the nose / shoulders and the feet below the ankles.
      float fraction, minFraction, maxFraction;
      switch (mode)
      {
        case FramingMode.Lying:
          fraction = (max.x - min.x) * 1.25f;
          minFraction = 0.5f;
          maxFraction = 0.95f;
          break;
        case FramingMode.UpperBody:
          fraction = (max.y - min.y) * 1.3f;
          minFraction = 0.3f;
          maxFraction = 0.85f;
          break;
        default:
          fraction = (max.y - min.y) * 1.15f;
          minFraction = 0.5f;
          maxFraction = 0.9f;
          break;
      }

      // Floor exercises are framed once in position; a standing person isn't "too far", they're not down yet.
      if (mode == FramingMode.Lying)
      {
        var torso = PoseMath.InclinationFromUp(frame.Upright(PoseLandmark.LeftHip), frame.Upright(PoseLandmark.LeftShoulder));
        if (!float.IsNaN(torso) && (torso < 45f || torso > 135f))
        {
          return new FramingResult(FramingIssue.NotInPosition, "Get into the starting position on the floor.", fraction);
        }
      }

      if (outside)
      {
        return fraction > maxFraction
          ? new FramingResult(FramingIssue.TooClose, "Step back so your whole body fits in the frame.", fraction)
          : new FramingResult(FramingIssue.OutOfFrame, "Show your full body: move to the centre of the frame.", fraction);
      }
      if (fraction > maxFraction)
      {
        return new FramingResult(FramingIssue.TooClose, "Step back a little.", fraction);
      }
      if (fraction < minFraction)
      {
        return new FramingResult(FramingIssue.TooFar, "Move closer to the camera.", fraction);
      }

      if (view != CameraView.Any)
      {
        var ratio = ShoulderToTorsoRatio(frame);
        if (view == CameraView.Side && ratio > SideOnMaxRatio)
        {
          return new FramingResult(FramingIssue.TurnSideOn, "Turn side-on to the camera.", fraction);
        }
        if (view == CameraView.Front && ratio < FacingMinRatio)
        {
          return new FramingResult(FramingIssue.FaceCamera, "Face the camera (or turn to about 45°).", fraction);
        }
      }

      return new FramingResult(FramingIssue.None, "Great, hold still...", fraction);
    }

    /// <summary>Shoulder width relative to torso length, in the upright 2D view (aspect-correct pixels).</summary>
    public static float ShoulderToTorsoRatio(PoseFrame frame)
    {
      var ls = frame.Upright(PoseLandmark.LeftShoulder);
      var rs = frame.Upright(PoseLandmark.RightShoulder);
      var lh = frame.Upright(PoseLandmark.LeftHip);
      var rh = frame.Upright(PoseLandmark.RightHip);
      var torso = Vector2.Distance((ls + rs) * 0.5f, (lh + rh) * 0.5f);
      return torso > 1e-4f ? Vector2.Distance(ls, rs) / torso : 0f;
    }

    /// <summary>Position in the visible view, 0..1 on both axes with y up.</summary>
    private static Vector2 ViewportPosition(PoseFrame frame, PoseLandmark landmark, Vector2 viewport)
    {
      if (frame.HasScreen && viewport.x > 0f && viewport.y > 0f)
      {
        var s = frame.Screen[(int)landmark];
        return new Vector2(s.x / viewport.x, s.y / viewport.y);
      }
      var p = frame.Image[(int)landmark];
      return new Vector2(p.x, 1f - p.y);
    }
  }
}
