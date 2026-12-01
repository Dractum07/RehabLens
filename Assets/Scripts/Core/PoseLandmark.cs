namespace RehabLens.Core
{
  /// <summary>
  ///   The 33 BlazePose landmarks, in MediaPipe's output order (the enum value is the index into
  ///   PoseLandmarkerResult.poseLandmarks[n].landmarks). Exercise configs refer to these by name.
  /// </summary>
  public enum PoseLandmark
  {
    Nose = 0,
    LeftEyeInner = 1,
    LeftEye = 2,
    LeftEyeOuter = 3,
    RightEyeInner = 4,
    RightEye = 5,
    RightEyeOuter = 6,
    LeftEar = 7,
    RightEar = 8,
    MouthLeft = 9,
    MouthRight = 10,
    LeftShoulder = 11,
    RightShoulder = 12,
    LeftElbow = 13,
    RightElbow = 14,
    LeftWrist = 15,
    RightWrist = 16,
    LeftPinky = 17,
    RightPinky = 18,
    LeftIndex = 19,
    RightIndex = 20,
    LeftThumb = 21,
    RightThumb = 22,
    LeftHip = 23,
    RightHip = 24,
    LeftKnee = 25,
    RightKnee = 26,
    LeftAnkle = 27,
    RightAnkle = 28,
    LeftHeel = 29,
    RightHeel = 30,
    LeftFootIndex = 31,
    RightFootIndex = 32,
  }

  public static class PoseLandmarks
  {
    public const int Count = 33;

    /// <summary>Returns the same landmark on the other side of the body (Nose maps to itself).</summary>
    public static PoseLandmark Mirror(PoseLandmark landmark)
    {
      var i = (int)landmark;
      if (i >= 1 && i <= 3)
      {
        return (PoseLandmark)(i + 3);
      }
      if (i >= 4 && i <= 6)
      {
        return (PoseLandmark)(i - 3);
      }
      if (i >= 7)
      {
        // From LeftEar (7) onwards, left/right pairs alternate odd/even.
        return (PoseLandmark)(i % 2 == 1 ? i + 1 : i - 1);
      }
      return landmark;
    }
  }
}
