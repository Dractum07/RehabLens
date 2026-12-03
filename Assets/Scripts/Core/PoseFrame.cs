using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>
  ///   One pose-tracking result, decoupled from MediaPipe's types so the analysis code (and its
  ///   tests) don't depend on the native plugin. Arrays are indexed by <see cref="PoseLandmark" />.
  /// </summary>
  public sealed class PoseFrame
  {
    /// <summary>Metric 3D coordinates (MediaPipe world landmarks, hip-centred).</summary>
    public readonly Vector3[] World = new Vector3[PoseLandmarks.Count];

    /// <summary>Normalized image coordinates: x, y in 0..1 with y pointing down; z is relative depth.</summary>
    public readonly Vector3[] Image = new Vector3[PoseLandmarks.Count];

    public readonly float[] Visibility = new float[PoseLandmarks.Count];

    /// <summary>
    ///   Upright on-screen positions (pixels, y up), filled in by the app layer when the overlay
    ///   is laid out. Only valid when <see cref="HasScreen" /> is true. Used for gravity-relative
    ///   metrics (Inclination) on the assumption that the phone is propped upright.
    /// </summary>
    public readonly Vector2[] Screen = new Vector2[PoseLandmarks.Count];

    public bool HasPose;
    public bool HasScreen;

    /// <summary>Seconds, monotonically increasing for one tracking run.</summary>
    public double Timestamp;

    public int ImageWidth = 1;
    public int ImageHeight = 1;

    public void CopyFrom(PoseFrame other)
    {
      HasPose = other.HasPose;
      HasScreen = other.HasScreen;
      Timestamp = other.Timestamp;
      ImageWidth = other.ImageWidth;
      ImageHeight = other.ImageHeight;
      System.Array.Copy(other.World, World, PoseLandmarks.Count);
      System.Array.Copy(other.Image, Image, PoseLandmarks.Count);
      System.Array.Copy(other.Visibility, Visibility, PoseLandmarks.Count);
      System.Array.Copy(other.Screen, Screen, PoseLandmarks.Count);
    }

    /// <summary>Image coordinates scaled to pixels, so 2D angles aren't distorted by the aspect ratio.</summary>
    public Vector2 ImagePixels(PoseLandmark landmark)
    {
      var p = Image[(int)landmark];
      return new Vector2(p.x * ImageWidth, p.y * ImageHeight);
    }

    /// <summary>
    ///   Position in an upright, y-up 2D frame: the screen projection when available, otherwise
    ///   the image itself (y flipped), which is only upright if the camera image is.
    /// </summary>
    public Vector2 Upright(PoseLandmark landmark)
    {
      if (HasScreen)
      {
        return Screen[(int)landmark];
      }
      var p = ImagePixels(landmark);
      return new Vector2(p.x, -p.y);
    }
  }
}
