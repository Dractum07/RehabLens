using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  public class PoseMathTests
  {
    [Test]
    public void JointAngle_RightAngle_Is90()
    {
      Assert.That(PoseMath.JointAngle(Vector3.up, Vector3.zero, Vector3.right), Is.EqualTo(90f).Within(1e-3f));
    }

    [Test]
    public void JointAngle_Straight_Is180()
    {
      Assert.That(PoseMath.JointAngle(Vector3.up, Vector3.zero, Vector3.down), Is.EqualTo(180f).Within(1e-3f));
    }

    [Test]
    public void JointAngle_IsIndependentOfScaleAndPosition()
    {
      var a = PoseMath.JointAngle(new Vector3(1, 2, 3), new Vector3(0, 0, 0), new Vector3(-2, 1, 0.5f));
      var b = PoseMath.JointAngle(new Vector3(10, 20, 30) + Vector3.one * 5, Vector3.one * 5, new Vector3(-20, 10, 5) + Vector3.one * 5);
      Assert.That(b, Is.EqualTo(a).Within(1e-3f));
    }

    [Test]
    public void JointAngle_ZeroLengthSegment_IsNaN()
    {
      Assert.That(float.IsNaN(PoseMath.JointAngle(Vector3.zero, Vector3.zero, Vector3.right)));
    }

    [TestCase(0f, 1f, 0f)]
    [TestCase(1f, 0f, 90f)]
    [TestCase(-1f, 0f, 90f)]
    [TestCase(0f, -1f, 180f)]
    [TestCase(1f, 1f, 45f)]
    public void InclinationFromUp(float dx, float dy, float expected)
    {
      Assert.That(PoseMath.InclinationFromUp(Vector2.zero, new Vector2(dx, dy)), Is.EqualTo(expected).Within(1e-3f));
    }

    [Test]
    public void DistanceRatio()
    {
      Assert.That(PoseMath.DistanceRatio(Vector3.zero, Vector3.right * 3, Vector3.zero, Vector3.up * 2), Is.EqualTo(1.5f).Within(1e-5f));
      Assert.That(float.IsNaN(PoseMath.DistanceRatio(Vector3.zero, Vector3.right, Vector3.one, Vector3.one)));
    }

    [Test]
    public void Mirror_SwapsSidesAndKeepsNose()
    {
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.Nose), Is.EqualTo(PoseLandmark.Nose));
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.LeftEyeInner), Is.EqualTo(PoseLandmark.RightEyeInner));
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.RightEyeOuter), Is.EqualTo(PoseLandmark.LeftEyeOuter));
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.LeftEar), Is.EqualTo(PoseLandmark.RightEar));
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.MouthRight), Is.EqualTo(PoseLandmark.MouthLeft));
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.LeftKnee), Is.EqualTo(PoseLandmark.RightKnee));
      Assert.That(PoseLandmarks.Mirror(PoseLandmark.RightFootIndex), Is.EqualTo(PoseLandmark.LeftFootIndex));
      for (var i = 0; i < PoseLandmarks.Count; i++)
      {
        var l = (PoseLandmark)i;
        Assert.That(PoseLandmarks.Mirror(PoseLandmarks.Mirror(l)), Is.EqualTo(l));
        var name = l.ToString();
        var mirrored = PoseLandmarks.Mirror(l).ToString();
        if (name.StartsWith("Left"))
        {
          Assert.That(mirrored, Is.EqualTo("Right" + name.Substring(4)));
        }
        else if (name.StartsWith("Right"))
        {
          Assert.That(mirrored, Is.EqualTo("Left" + name.Substring(5)));
        }
        else if (name.StartsWith("Mouth"))
        {
          Assert.That(mirrored, Is.Not.EqualTo(name));
        }
      }
    }
  }
}
