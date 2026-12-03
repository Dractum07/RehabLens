using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  /// <summary>Behaviour of the shipped exercise configs on synthetic movements.</summary>
  public class ExerciseRulesTests
  {
    private const double Fps = 30;

    private static ExerciseDefinition Load(string id) => TestCatalog.LoadAll().First(e => e.Id == id);

    private static List<TrackerEvent> Run(ExerciseSessionTracker tracker, double seconds, Action<PoseFrame, double> pose)
    {
      var events = new List<TrackerEvent>();
      tracker.EventRaised += events.Add;
      var frame = TestPoses.Visible();
      for (var i = 0; i <= seconds * Fps; i++)
      {
        var t = i / Fps;
        frame.Timestamp = t;
        pose(frame, t);
        tracker.Update(frame);
      }
      tracker.EventRaised -= events.Add;
      return events;
    }

    /// <summary>Linear interpolation through keyframes one second apart.</summary>
    private static float[] Keys(double t, float[][] keyframes)
    {
      var i = Math.Min((int)t, keyframes.Length - 2);
      var k = (float)(t - i);
      var a = keyframes[i];
      var b = keyframes[i + 1];
      var result = new float[a.Length];
      for (var j = 0; j < a.Length; j++)
      {
        result[j] = Mathf.Lerp(a[j], b[j], k);
      }
      return result;
    }

    // ---- geometry ----------------------------------------------------------------------------

    [Test]
    public void SignedOffset_IsPositiveAboveTheLine()
    {
      Assert.That(PoseMath.SignedOffsetFromLine(new Vector2(0, 0), new Vector2(5, 1), new Vector2(10, 0)), Is.EqualTo(0.1f).Within(1e-4f));
      Assert.That(PoseMath.SignedOffsetFromLine(new Vector2(0, 0), new Vector2(5, -1), new Vector2(10, 0)), Is.EqualTo(-0.1f).Within(1e-4f));
      Assert.That(PoseMath.SignedOffsetFromLine(new Vector2(10, 0), new Vector2(5, 1), new Vector2(0, 0)), Is.EqualTo(0.1f).Within(1e-4f), "independent of direction");
      Assert.That(float.IsNaN(PoseMath.SignedOffsetFromLine(new Vector2(0, 0), new Vector2(1, 5), new Vector2(0, 10))), "vertical line: above/below undefined");
    }

    [Test]
    public void AheadOffset_IsInFootLengths()
    {
      Assert.That(PoseMath.AheadOffset(new Vector2(0, 0), new Vector2(2, 0), new Vector2(3, 5), 0.1f), Is.EqualTo(0.5f).Within(1e-4f));
      Assert.That(PoseMath.AheadOffset(new Vector2(0, 0), new Vector2(-2, 0), new Vector2(-1, 5), 0.1f), Is.EqualTo(-0.5f).Within(1e-4f));
      Assert.That(float.IsNaN(PoseMath.AheadOffset(Vector2.zero, new Vector2(0.01f, 0), Vector2.one, 0.1f)), "foot seen end-on");
    }

    // ---- per-rep records ---------------------------------------------------------------------

    private static void SetSquat(PoseFrame frame, float kneeDegrees, float torsoLean)
    {
      frame.HasScreen = true;
      foreach (var right in new[] { false, true })
      {
        PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
        var x = right ? 0.15f : -0.15f;
        TestPoses.SetAngle(frame, L(PoseLandmark.LeftHip), L(PoseLandmark.LeftKnee), L(PoseLandmark.LeftAnkle), kneeDegrees, new Vector3(x, 0f, 0f));
        // SetAngle offsets both ankles the same way, so knee and ankle gaps stay equal (no caving).
        var sx = (right ? 600f : 400f);
        var rad = torsoLean * Mathf.Deg2Rad;
        frame.Screen[(int)L(PoseLandmark.LeftHip)] = new Vector2(sx, 800f);
        frame.Screen[(int)L(PoseLandmark.LeftShoulder)] = new Vector2(sx + Mathf.Sin(rad) * 300f, 800f + Mathf.Cos(rad) * 300f);
      }
    }

    [Test]
    public void Squat_RecordsEachRep_AndFlagsTorsoLean()
    {
      var tracker = new ExerciseSessionTracker(Load("squat"));
      // Stand still for 1 s (as after the countdown), then 175 -> 85 -> 175, 2 s per rep; the
      // third rep leans the torso 55 degrees.
      var events = Run(tracker, 7.2, (f, t) =>
      {
        var knee = t < 1 ? 175f : 130f + 45f * Mathf.Cos((float)(Math.PI * (t - 1)));
        var lean = t > 5.0 && t < 7.0 && knee < 140f ? 55f : 10f;
        SetSquat(f, knee, lean);
      });

      Assert.That(tracker.Reps, Is.EqualTo(3));
      Assert.That(tracker.GoodReps, Is.EqualTo(2));
      Assert.That(tracker.RepRecords.Count, Is.EqualTo(3));
      var clean = tracker.RepRecords[0];
      Assert.That(clean.Index, Is.EqualTo(1));
      Assert.That(clean.Faults, Is.Empty);
      Assert.That(clean.FormScore, Is.EqualTo(100f));
      Assert.That(clean.Duration, Is.InRange(0.8f, 2.2f));
      Assert.That(clean.MinValue, Is.LessThan(100f));
      Assert.That(clean.MaxValue, Is.GreaterThan(160f));
      var leaning = tracker.RepRecords[2];
      Assert.That(leaning.Faults, Has.Some.Contains("chest up"));
      Assert.That(leaning.FormScore, Is.LessThan(100f));
      Assert.That(events.Any(e => e.Kind == TrackerEventKind.FaultStarted), Is.True);
      Assert.That(tracker.AccuracyPercent, Is.EqualTo(100f * 2 / 3).Within(0.1f));
    }

    // ---- jumping jacks: full open + close ----------------------------------------------------

    /// <param name="arm">Hip-shoulder-elbow angle (both arms).</param>
    /// <param name="wristY">Screen height of the wrists (nose at 1000, shoulders 850, hips 550).</param>
    /// <param name="feet">Ankle gap as a multiple of shoulder width.</param>
    private static void SetJack(PoseFrame frame, float arm, float wristY, float feet)
    {
      frame.HasScreen = true;
      frame.Screen[(int)PoseLandmark.Nose] = new Vector2(500f, 1000f);
      foreach (var right in new[] { false, true })
      {
        PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
        var x = right ? 0.2f : -0.2f;
        TestPoses.SetAngle(frame, L(PoseLandmark.LeftHip), L(PoseLandmark.LeftShoulder), L(PoseLandmark.LeftElbow), arm, new Vector3(x, 0f, 0f));
        frame.World[(int)L(PoseLandmark.LeftAnkle)] = new Vector3(x * feet, -1.2f, 0f);
        var sx = right ? 600f : 400f;
        frame.Screen[(int)L(PoseLandmark.LeftShoulder)] = new Vector2(sx, 850f);
        frame.Screen[(int)L(PoseLandmark.LeftHip)] = new Vector2(sx, 550f);
        frame.Screen[(int)L(PoseLandmark.LeftWrist)] = new Vector2(sx + (right ? 150f : -150f), wristY);
      }
    }

    [Test]
    public void JumpingJack_CountsOnlyFullOpenAndClose_AndNamesWhatWasMissing()
    {
      var tracker = new ExerciseSessionTracker(Load("jumping_jack"));
      var closed = new[] { 20f, 600f, 0.5f };
      var open = new[] { 165f, 1150f, 2.0f };
      var narrowFeet = new[] { 165f, 1150f, 1.0f };
      var armsHalfway = new[] { 95f, 800f, 2.0f };
      var keys = new[] { closed, closed, open, closed, narrowFeet, closed, armsHalfway, closed, open, closed };
      var events = Run(tracker, keys.Length - 1, (f, t) =>
      {
        var k = Keys(t, keys);
        SetJack(f, k[0], k[1], k[2]);
      });

      Assert.That(tracker.Reps, Is.EqualTo(2));
      var misses = events.Where(e => e.Kind == TrackerEventKind.PartialRep).Select(e => e.Message).ToList();
      Assert.That(misses, Has.Some.EqualTo("Jump your feet wider."));
      Assert.That(misses, Has.Some.EqualTo("Raise your arms all the way overhead."));
      Assert.That(tracker.PartialReps, Is.EqualTo(2));
    }

    // ---- plank: timer pauses on sag, chime-able "cleared" event --------------------------------

    /// <param name="hipOffset">Hip height above (+) / below (-) the shoulder-ankle line, as a fraction of its length.</param>
    private static void SetPlank(PoseFrame frame, float hipOffset)
    {
      frame.HasScreen = true;
      foreach (var right in new[] { false, true })
      {
        PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
        var dy = right ? 5f : 0f;
        frame.Screen[(int)L(PoseLandmark.LeftShoulder)] = new Vector2(300f, 600f + dy);
        frame.Screen[(int)L(PoseLandmark.LeftAnkle)] = new Vector2(900f, 600f + dy);
        frame.Screen[(int)L(PoseLandmark.LeftHip)] = new Vector2(600f, 600f + dy + hipOffset * 600f);
        TestPoses.SetAngle(frame, L(PoseLandmark.LeftHip), L(PoseLandmark.LeftShoulder), L(PoseLandmark.LeftElbow), 90f,
          new Vector3(right ? 0.2f : -0.2f, 0f, 0f));
      }
    }

    [Test]
    public void Plank_TimerPausesWhileHipsSag_AndReportsTheCorrection()
    {
      var tracker = new ExerciseSessionTracker(Load("plank"));
      // Good 0-3 s, hips sagging 3-6 s, good again 6-9 s.
      var events = Run(tracker, 9, (f, t) => SetPlank(f, t >= 3 && t < 6 ? -0.12f : 0f));

      Assert.That(tracker.TimeInPositionSeconds, Is.EqualTo(8.7f).Within(0.15f));
      // Timer: 0.3 -> 3.4 (fault confirmed after 0.4 s), then 6.3 (cleared after 0.3 s) -> 9.0.
      Assert.That(tracker.HoldSeconds, Is.EqualTo(5.8f).Within(0.2f));
      Assert.That(tracker.FaultCounts.Keys, Has.Some.Contains("sagging"));
      Assert.That(tracker.FaultCounts.Keys, Has.None.Contains("too high"));
      Assert.That(events.Any(e => e.Kind == TrackerEventKind.FaultCleared && e.Message.Contains("sagging")));
    }

    [Test]
    public void Plank_PikedHips_AreAFaultToo()
    {
      var tracker = new ExerciseSessionTracker(Load("plank"));
      Run(tracker, 3, (f, t) => SetPlank(f, 0.12f));
      Assert.That(tracker.ActiveCue, Does.Contain("too high"));
      Assert.That(tracker.HoldSeconds, Is.LessThan(0.6f));
    }

    // ---- high knees: knee height, alternating ------------------------------------------------

    private static void SetKnees(PoseFrame frame, float leftKnee, float rightKnee)
    {
      frame.HasScreen = true;
      foreach (var right in new[] { false, true })
      {
        PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
        var x = right ? 600f : 400f;
        frame.Screen[(int)L(PoseLandmark.LeftHip)] = new Vector2(x, 1000f);
        frame.Screen[(int)L(PoseLandmark.LeftShoulder)] = new Vector2(x, 1300f);
        frame.Screen[(int)L(PoseLandmark.LeftKnee)] = new Vector2(x, 1000f + (right ? rightKnee : leftKnee) * 300f);
      }
    }

    [Test]
    public void HighKnees_CountsEachKneeLiftToHipHeight()
    {
      var tracker = new ExerciseSessionTracker(Load("high_knees"));
      // Standing until the given start time, then one knee lift per second.
      float Lift(double t) => t < 0 ? -0.85f : -0.85f + 0.85f * 0.5f * (1f - Mathf.Cos((float)(2 * Math.PI * t)));
      Run(tracker, 5.6, (f, t) => SetKnees(f, Lift(t - 1.0), Lift(t - 1.5)));
      Assert.That(tracker.Reps, Is.InRange(7, 8));

      var lazy = new ExerciseSessionTracker(Load("high_knees"));
      // Knees only to about a quarter below hip height: partials, no reps.
      Run(lazy, 3.2, (f, t) => SetKnees(f, -0.85f + 0.7f * (Lift(t - 1.0) + 0.85f), -0.85f));
      Assert.That(lazy.Reps, Is.EqualTo(0));
      Assert.That(lazy.PartialReps, Is.GreaterThan(0));
    }
  }
}
