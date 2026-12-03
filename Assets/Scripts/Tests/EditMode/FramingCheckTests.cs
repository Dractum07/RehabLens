using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  public class FramingCheckTests
  {
    private static readonly Vector2 Viewport = new Vector2(1080f, 2400f);

    /// <summary>
    ///   A standing person in screen pixels (y up) whose nose-to-ankle span gives the requested
    ///   framing fraction. <paramref name="bottom" /> is the ankles' height as a fraction of the screen.
    /// </summary>
    private static PoseFrame Standing(float fraction, bool sideOn = false, float bottom = 0.05f)
    {
      var frame = TestPoses.Visible();
      frame.HasScreen = true;
      var h = fraction * Viewport.y / 1.15f;
      var y0 = bottom * Viewport.y;
      var cx = Viewport.x * 0.5f;
      void Pair(PoseLandmark left, float height, float halfWidth)
      {
        var w = sideOn ? h * 0.01f : halfWidth * h;
        frame.Screen[(int)left] = new Vector2(cx - w, y0 + height * h);
        frame.Screen[(int)PoseLandmarks.Mirror(left)] = new Vector2(cx + w, y0 + height * h);
      }
      Pair(PoseLandmark.LeftAnkle, 0f, 0.07f);
      Pair(PoseLandmark.LeftKnee, 0.27f, 0.07f);
      Pair(PoseLandmark.LeftHip, 0.52f, 0.09f);
      Pair(PoseLandmark.LeftWrist, 0.5f, 0.15f);
      Pair(PoseLandmark.LeftElbow, 0.66f, 0.15f);
      Pair(PoseLandmark.LeftShoulder, 0.82f, 0.13f);
      frame.Screen[(int)PoseLandmark.Nose] = new Vector2(cx, y0 + h);
      return frame;
    }

    /// <summary>A person lying side-on along the screen width, with the given framing fraction.</summary>
    private static PoseFrame Lying(float fraction)
    {
      var frame = TestPoses.Visible();
      frame.HasScreen = true;
      var length = fraction * Viewport.x / 1.25f;
      var x0 = (Viewport.x - length) * 0.5f;
      var y = Viewport.y * 0.3f;
      void Pair(PoseLandmark left, float along)
      {
        frame.Screen[(int)left] = new Vector2(x0 + along * length, y);
        frame.Screen[(int)PoseLandmarks.Mirror(left)] = new Vector2(x0 + along * length, y + 4f);
      }
      Pair(PoseLandmark.LeftShoulder, 0f);
      Pair(PoseLandmark.LeftHip, 0.4f);
      Pair(PoseLandmark.LeftKnee, 0.7f);
      Pair(PoseLandmark.LeftAnkle, 1f);
      Pair(PoseLandmark.LeftElbow, 0.05f);
      Pair(PoseLandmark.LeftWrist, 0.1f);
      frame.Screen[(int)PoseLandmark.Nose] = new Vector2(x0 - 40f, y + 20f);
      return frame;
    }

    [Test]
    public void WellFramedStandingPerson_IsOk()
    {
      var result = FramingCheck.Evaluate(Standing(0.7f), FramingMode.FullBody, CameraView.Front, Viewport);
      Assert.That(result.Ok, Is.True, result.Message);
      Assert.That(result.BodyFraction, Is.EqualTo(0.7f).Within(0.01f));
    }

    [Test]
    public void NoPose_IsNotOk()
    {
      Assert.That(FramingCheck.Evaluate(null, FramingMode.FullBody, CameraView.Any, Viewport).Issue, Is.EqualTo(FramingIssue.NoPerson));
    }

    [TestCase(0.3f, FramingIssue.TooFar)]
    [TestCase(0.45f, FramingIssue.TooFar)]
    [TestCase(0.55f, FramingIssue.None)]
    [TestCase(0.88f, FramingIssue.None)]
    [TestCase(0.95f, FramingIssue.TooClose)]
    public void BodyMustFill50To90PercentOfTheHeight(float fraction, FramingIssue expected)
    {
      Assert.That(FramingCheck.Evaluate(Standing(fraction, bottom: 0.02f), FramingMode.FullBody, CameraView.Any, Viewport).Issue, Is.EqualTo(expected));
    }

    [Test]
    public void FeetOutOfView_AsksToShowTheFullBody()
    {
      var result = FramingCheck.Evaluate(Standing(0.7f, bottom: -0.05f), FramingMode.FullBody, CameraView.Any, Viewport);
      Assert.That(result.Issue, Is.EqualTo(FramingIssue.OutOfFrame));
      Assert.That(result.Message, Does.Contain("full body"));
    }

    [Test]
    public void LowVisibility_IsNotOk()
    {
      var frame = Standing(0.7f);
      frame.Visibility[(int)PoseLandmark.LeftKnee] = 0.4f;
      frame.Visibility[(int)PoseLandmark.RightKnee] = 0.4f;
      Assert.That(FramingCheck.Evaluate(frame, FramingMode.FullBody, CameraView.Front, Viewport).Issue, Is.EqualTo(FramingIssue.NotFullyVisible));
    }

    [Test]
    public void SideOnExercise_NeedsOnlyTheNearSideVisible()
    {
      var frame = Standing(0.7f, sideOn: true);
      frame.Visibility[(int)PoseLandmark.RightKnee] = 0.2f;
      frame.Visibility[(int)PoseLandmark.RightAnkle] = 0.2f;
      Assert.That(FramingCheck.Evaluate(frame, FramingMode.FullBody, CameraView.Side, Viewport).Ok, Is.True);
    }

    [Test]
    public void ViewMismatch_AsksToTurn()
    {
      Assert.That(FramingCheck.Evaluate(Standing(0.7f), FramingMode.FullBody, CameraView.Side, Viewport).Issue, Is.EqualTo(FramingIssue.TurnSideOn));
      Assert.That(FramingCheck.Evaluate(Standing(0.7f, sideOn: true), FramingMode.FullBody, CameraView.Front, Viewport).Issue, Is.EqualTo(FramingIssue.FaceCamera));
    }

    [Test]
    public void UpperBodyExercise_IgnoresLegs()
    {
      // Legs below the bottom edge; nose-to-hip span is still well framed.
      var result = FramingCheck.Evaluate(Standing(1.0f, bottom: -0.25f), FramingMode.UpperBody, CameraView.Front, Viewport);
      Assert.That(result.Ok, Is.True, result.Message);
    }

    [Test]
    public void LyingExercise_IsFramedAcrossTheWidth_OnceInPosition()
    {
      Assert.That(FramingCheck.Evaluate(Lying(0.75f), FramingMode.Lying, CameraView.Side, Viewport).Ok, Is.True);
      Assert.That(FramingCheck.Evaluate(Lying(0.3f), FramingMode.Lying, CameraView.Side, Viewport).Issue, Is.EqualTo(FramingIssue.TooFar));
      Assert.That(FramingCheck.Evaluate(Standing(0.7f, sideOn: true), FramingMode.Lying, CameraView.Side, Viewport).Issue, Is.EqualTo(FramingIssue.NotInPosition));
    }
  }
}
