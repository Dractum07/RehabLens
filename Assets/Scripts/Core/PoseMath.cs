using UnityEngine;

namespace RehabLens.Core
{
  public static class PoseMath
  {
    private const float Epsilon = 1e-9f;

    /// <summary>
    ///   Angle in degrees (0..180) at joint <paramref name="b" /> between segments b→a and b→c,
    ///   e.g. hip-knee-ankle gives the knee angle. NaN if either segment has zero length.
    /// </summary>
    public static float JointAngle(Vector3 a, Vector3 b, Vector3 c)
    {
      var ba = a - b;
      var bc = c - b;
      if (ba.sqrMagnitude < Epsilon || bc.sqrMagnitude < Epsilon)
      {
        return float.NaN;
      }
      var cos = Vector3.Dot(ba, bc) / (ba.magnitude * bc.magnitude);
      return Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
    }

    /// <summary>
    ///   Angle in degrees (0..180) between the segment from→to and straight up (+y):
    ///   0 = pointing up, 90 = horizontal, 180 = pointing down. NaN for a zero-length segment.
    /// </summary>
    public static float InclinationFromUp(Vector2 from, Vector2 to)
    {
      var d = to - from;
      if (d.sqrMagnitude < Epsilon)
      {
        return float.NaN;
      }
      return Mathf.Acos(Mathf.Clamp(d.y / d.magnitude, -1f, 1f)) * Mathf.Rad2Deg;
    }

    /// <summary>
    ///   Signed distance of <paramref name="point" /> from the line start→end, divided by the line's
    ///   length: positive when the point is above the line (towards +y), negative below. NaN for a
    ///   zero-length or vertical line (where "above" is undefined). For a shoulder-hip-ankle body
    ///   line, ±0.066 is about a 165° body angle and ±0.09 about 160° when the hip is midway.
    /// </summary>
    public static float SignedOffsetFromLine(Vector2 start, Vector2 point, Vector2 end)
    {
      var d = end - start;
      var length = d.magnitude;
      if (length < Epsilon)
      {
        return float.NaN;
      }
      var normal = new Vector2(-d.y, d.x) / length;
      if (Mathf.Abs(normal.y) < 0.2f)
      {
        return float.NaN;
      }
      if (normal.y < 0f)
      {
        normal = -normal;
      }
      return Vector2.Dot(point - start, normal) / length;
    }

    /// <summary>
    ///   How far <paramref name="knee" /> is past the toes along the heel→toe direction, in foot
    ///   lengths (positive = past the toes). NaN if the foot is shorter than <paramref name="minFootLength" />
    ///   (seen end-on, so the direction is meaningless).
    /// </summary>
    public static float AheadOffset(Vector2 heel, Vector2 toe, Vector2 knee, float minFootLength)
    {
      var foot = toe - heel;
      var length = foot.magnitude;
      if (length < Mathf.Max(minFootLength, Epsilon))
      {
        return float.NaN;
      }
      return Vector2.Dot(knee - toe, foot / length) / length;
    }

    /// <summary>|a-b| / |c-d|, NaN if the denominator is zero.</summary>
    public static float DistanceRatio(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
      var denominator = (c - d).magnitude;
      if (denominator < Epsilon)
      {
        return float.NaN;
      }
      return (a - b).magnitude / denominator;
    }
  }
}
