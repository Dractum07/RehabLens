using UnityEngine;

namespace RehabLens.Core.Tests
{
  /// <summary>Builds synthetic <see cref="PoseFrame" />s with exact joint geometry.</summary>
  internal static class TestPoses
  {
    public static PoseFrame Visible(double timestamp = 0)
    {
      var frame = new PoseFrame { HasPose = true, Timestamp = timestamp, ImageWidth = 640, ImageHeight = 480 };
      for (var i = 0; i < PoseLandmarks.Count; i++)
      {
        frame.Visibility[i] = 1f;
        // Spread points out so no metric is accidentally degenerate.
        frame.World[i] = new Vector3(i * 0.01f, i * 0.02f, 0f);
        frame.Image[i] = new Vector3(0.3f + i * 0.01f, 0.2f + i * 0.015f, 0f);
      }
      return frame;
    }

    /// <summary>Places a, b, c (world space) so the angle at b is <paramref name="degrees" />.</summary>
    public static void SetAngle(PoseFrame frame, PoseLandmark a, PoseLandmark b, PoseLandmark c, float degrees, Vector3 origin)
    {
      frame.World[(int)b] = origin;
      frame.World[(int)a] = origin + Vector3.up * 0.4f;
      frame.World[(int)c] = origin + Quaternion.Euler(0f, 0f, degrees) * Vector3.up * 0.4f;
    }

    /// <summary>Sets a two-point upright (screen-space) segment at <paramref name="degreesFromUp" />.</summary>
    public static void SetInclination(PoseFrame frame, PoseLandmark from, PoseLandmark to, float degreesFromUp)
    {
      frame.HasScreen = true;
      var origin = new Vector2(500f, 500f) + new Vector2((int)from * 3f, 0f);
      frame.Screen[(int)from] = origin;
      var rad = degreesFromUp * Mathf.Deg2Rad;
      frame.Screen[(int)to] = origin + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 200f;
    }
  }
}
