using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  public class ExerciseSessionTrackerTests
  {
    private const double Fps = 30;

    /// <summary>A consistent leg: knee angle at the knee, hip angle between torso and thigh.</summary>
    private static void SetLeg(PoseFrame frame, float kneeDegrees, float hipDegrees, bool right = false)
    {
      PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
      var origin = right ? new Vector3(0.3f, 0f, 0f) : Vector3.zero;
      var knee = origin;
      var hip = knee + Vector3.up * 0.45f;
      var ankle = knee + Quaternion.Euler(0f, 0f, kneeDegrees) * Vector3.up * 0.45f;
      var shoulder = hip + Quaternion.Euler(0f, 0f, -hipDegrees) * Vector3.down * 0.5f;
      frame.World[(int)L(PoseLandmark.LeftKnee)] = knee;
      frame.World[(int)L(PoseLandmark.LeftHip)] = hip;
      frame.World[(int)L(PoseLandmark.LeftAnkle)] = ankle;
      frame.World[(int)L(PoseLandmark.LeftShoulder)] = shoulder;
    }

    private static List<TrackerEvent> Run(ExerciseSessionTracker tracker, double seconds, System.Action<PoseFrame, double> pose)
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

    /// <summary>Oscillates between <paramref name="high" /> and <paramref name="low" />, starting high.</summary>
    private static float Wave(double t, double period, float high, float low)
      => low + (high - low) * 0.5f * (1f + Mathf.Cos((float)(2 * System.Math.PI * t / period)));

    [Test]
    public void SetLegProducesTheRequestedAngles()
    {
      var frame = TestPoses.Visible();
      SetLeg(frame, 123f, 77f);
      Assert.That(PoseMath.JointAngle(frame.World[(int)PoseLandmark.LeftHip], frame.World[(int)PoseLandmark.LeftKnee], frame.World[(int)PoseLandmark.LeftAnkle]),
        Is.EqualTo(123f).Within(0.01f));
      Assert.That(PoseMath.JointAngle(frame.World[(int)PoseLandmark.LeftShoulder], frame.World[(int)PoseLandmark.LeftHip], frame.World[(int)PoseLandmark.LeftKnee]),
        Is.EqualTo(77f).Within(0.01f));
    }

    [Test]
    public void GoodReps_AreCountedAndFinishAtTarget()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      var events = Run(tracker, 10, (f, t) => SetLeg(f, Wave(t, 2, 170, 80), 120));

      Assert.That(tracker.Reps, Is.EqualTo(3));
      Assert.That(tracker.GoodReps, Is.EqualTo(3));
      Assert.That(tracker.AccuracyPercent, Is.EqualTo(100f));
      Assert.That(tracker.IsComplete, Is.True);
      Assert.That(events.Count(e => e.Kind == TrackerEventKind.TargetReached), Is.EqualTo(1));
      Assert.That(tracker.FaultCounts, Is.Empty);
    }

    [Test]
    public void FaultAtThePeak_MarksTheRepBad()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      // Chest drops (hip angle 40) whenever the knee is deep.
      Run(tracker, 10, (f, t) =>
      {
        var knee = Wave(t, 2, 170, 80);
        SetLeg(f, knee, knee < 110 ? 40 : 120);
      });

      Assert.That(tracker.Reps, Is.EqualTo(3));
      Assert.That(tracker.GoodReps, Is.EqualTo(0));
      Assert.That(tracker.AccuracyPercent, Is.EqualTo(0f));
      Assert.That(tracker.FaultCounts["Chest up"], Is.EqualTo(3));
    }

    private static ExerciseDefinition AnyPhaseSquat(float duration = 0.1f) => TestConfigs.Compile(TestConfigs.SquatLike(RulePhase.Any, duration));

    [Test]
    public void FaultThatPersistsAcrossReps_MarksEveryRepBad()
    {
      var tracker = new ExerciseSessionTracker(AnyPhaseSquat());
      // Chest down (hip 40 < 50) for the whole session.
      Run(tracker, 10, (f, t) => SetLeg(f, Wave(t, 2, 170, 80), 40));

      Assert.That(tracker.Reps, Is.EqualTo(3));
      Assert.That(tracker.GoodReps, Is.EqualTo(0));
      Assert.That(tracker.FaultCounts["Chest up"], Is.EqualTo(1), "one continuous fault is flagged once");
    }

    [Test]
    public void MetricJitteringAtTheLimit_IsFlaggedOnce()
    {
      var tracker = new ExerciseSessionTracker(AnyPhaseSquat(0f));
      var faults = 0;
      tracker.EventRaised += e => faults += e.Kind == TrackerEventKind.FaultStarted ? 1 : 0;
      var frame = 0;
      // Hip flips between 45 (fault) and 55 (fine) every frame, standing still.
      Run(tracker, 3, (f, t) => SetLeg(f, 170, frame++ % 2 == 0 ? 45 : 55));

      Assert.That(faults, Is.EqualTo(1));
      Assert.That(tracker.FaultCounts["Chest up"], Is.EqualTo(1));
    }

    [Test]
    public void FaultClears_OnceBackInRangeForAMoment()
    {
      var tracker = new ExerciseSessionTracker(AnyPhaseSquat());
      Run(tracker, 2, (f, t) => SetLeg(f, 170, t < 1 ? 40 : 120));
      Assert.That(tracker.ActiveCue, Is.Null);
      Assert.That(tracker.ActiveFaultJoints, Is.Empty);
    }

    /// <summary>
    ///   A front-on shoulder press: world elbow angle for both arms, and upright screen positions with
    ///   the wrists at <paramref name="wristY" /> (shoulders at 800, nose at 950, hips at 500).
    /// </summary>
    private static void SetPress(PoseFrame frame, float elbowDegrees, float wristY)
    {
      frame.HasScreen = true;
      frame.Screen[(int)PoseLandmark.Nose] = new Vector2(500f, 950f);
      foreach (var right in new[] { false, true })
      {
        PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
        var x = right ? 600f : 400f;
        frame.Screen[(int)L(PoseLandmark.LeftShoulder)] = new Vector2(x, 800f);
        frame.Screen[(int)L(PoseLandmark.LeftHip)] = new Vector2(x, 500f);
        frame.Screen[(int)L(PoseLandmark.LeftWrist)] = new Vector2(x + (right ? 60f : -60f), wristY);
        TestPoses.SetAngle(frame, L(PoseLandmark.LeftShoulder), L(PoseLandmark.LeftElbow), L(PoseLandmark.LeftWrist), elbowDegrees,
          new Vector3(right ? 0.3f : -0.3f, 0f, 0f));
      }
    }

    [Test]
    public void ShoulderPress_LoweringArmsToTheSides_IsNotARep()
    {
      var press = TestCatalog.LoadAll().First(e => e.Id == "shoulder_press");
      var tracker = new ExerciseSessionTracker(press);
      // (elbow angle, wrist height): arms at sides, hands at shoulders, overhead.
      var sides = (170f, 450f);
      var shoulders = (85f, 850f);
      var overhead = (170f, 1200f);
      var keyframes = new[] { sides, shoulders, overhead, shoulders, sides, shoulders, overhead, shoulders };
      var events = Run(tracker, keyframes.Length - 1, (f, t) =>
      {
        var i = Mathf.Min((int)t, keyframes.Length - 2);
        var k = (float)t - i;
        SetPress(f, Mathf.Lerp(keyframes[i].Item1, keyframes[i + 1].Item1, k), Mathf.Lerp(keyframes[i].Item2, keyframes[i + 1].Item2, k));
      });

      Assert.That(tracker.Reps, Is.EqualTo(2));
      Assert.That(tracker.GoodReps, Is.EqualTo(2));
      Assert.That(tracker.PartialReps, Is.EqualTo(0), "lowering the arms to the sides is neither a rep nor a failed press");
      Assert.That(events.Any(e => e.Kind == TrackerEventKind.PartialRep), Is.False);
    }

    [Test]
    public void ShoulderPress_StoppingBelowTheHead_IsAMissWithTheCue()
    {
      var press = TestCatalog.LoadAll().First(e => e.Id == "shoulder_press");
      var tracker = new ExerciseSessionTracker(press);
      // Arms straighten but the hands stay in front of the face (wrists below the nose).
      var keyframes = new[] { (85f, 850f), (85f, 850f), (170f, 920f), (85f, 850f) };
      var events = Run(tracker, keyframes.Length - 1, (f, t) =>
      {
        var i = Mathf.Min((int)t, keyframes.Length - 2);
        var k = (float)t - i;
        SetPress(f, Mathf.Lerp(keyframes[i].Item1, keyframes[i + 1].Item1, k), Mathf.Lerp(keyframes[i].Item2, keyframes[i + 1].Item2, k));
      });

      Assert.That(tracker.Reps, Is.EqualTo(0));
      Assert.That(events.Any(e => e.Kind == TrackerEventKind.PartialRep && e.Message.Contains("above your head")));
    }

    [Test]
    public void ActiveFault_ExposesHighlightedJoints()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      var frame = TestPoses.Visible();
      SetLeg(frame, 170, 120);
      tracker.Update(frame);
      for (var i = 1; i <= 15; i++)
      {
        frame.Timestamp = i / Fps;
        SetLeg(frame, 85, 40);
        tracker.Update(frame);
      }
      Assert.That(tracker.ActiveCue, Is.EqualTo("Chest up"));
      Assert.That(tracker.ActiveFaultJoints, Is.EquivalentTo(new[] { PoseLandmark.LeftShoulder, PoseLandmark.LeftHip }));
    }

    [Test]
    public void ShallowRep_IsAPartialNotARep()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      var events = Run(tracker, 2, (f, t) => SetLeg(f, Wave(t, 2, 170, 120), 120));

      Assert.That(tracker.Reps, Is.EqualTo(0));
      Assert.That(tracker.PartialReps, Is.EqualTo(1));
      Assert.That(tracker.FaultCounts["Go lower"], Is.EqualTo(1));
      Assert.That(events.Any(e => e.Kind == TrackerEventKind.PartialRep && e.Message == "Go lower"));
    }

    [Test]
    public void LowVisibility_PausesCounting()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      Run(tracker, 6, (f, t) =>
      {
        SetLeg(f, Wave(t, 2, 170, 80), 120);
        f.Visibility[(int)PoseLandmark.LeftKnee] = 0.2f;
      });
      Assert.That(tracker.Reps, Is.EqualTo(0));
      Assert.That(float.IsNaN(tracker.PrimaryValue));
    }

    [Test]
    public void Hold_TimerRunsOnlyInGoodForm()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.HoldLike()));
      // 0-2s: knees bent (not in position). 2-7s: good form. 7-12s: hips sagging.
      Run(tracker, 12, (f, t) => SetLeg(f, t < 2 ? 90 : 175, t < 7 ? 175 : 140));

      // ~10 s in position minus the 0.3 s entry debounce; the timer stops when the hips sag.
      Assert.That(tracker.TimeInPositionSeconds, Is.EqualTo(9.7f).Within(0.15f));
      Assert.That(tracker.HoldSeconds, Is.EqualTo(4.7f).Within(0.15f));
      Assert.That(tracker.AccuracyPercent, Is.EqualTo(100f * 4.7f / 9.7f).Within(2f));
      Assert.That(tracker.FaultCounts["Hips level"], Is.EqualTo(1));
    }

    [Test]
    public void Hold_LosingThePose_DoesNotAddTime()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.HoldLike()));
      Run(tracker, 6, (f, t) =>
      {
        SetLeg(f, 175, 175);
        f.HasPose = t < 3;
      });
      Assert.That(tracker.HoldSeconds, Is.EqualTo(2.7f).Within(0.15f));
    }

    [Test]
    public void PerSide_CountsEachLegSeparately()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.Alternating()));
      // Legs alternate: right is half a period behind left. 4 periods of 1 s each.
      Run(tracker, 4.2, (f, t) =>
      {
        SetLeg(f, 170, Wave(t, 1, 175, 90));
        SetLeg(f, 170, Wave(t + 0.5, 1, 175, 90), right: true);
      });
      // Left completes 4 cycles; right starts at its peak, so its first half-cycle doesn't count.
      Assert.That(tracker.Reps, Is.EqualTo(7).Within(1));
      Assert.That(tracker.Reps, Is.GreaterThanOrEqualTo(7));
    }

    // Gaps (pose lost, or the set paused) ------------------------------------------------------

    /// <summary>Feeds <paramref name="count" /> frames of one leg pose at 30 fps, advancing <paramref name="t" />.</summary>
    private static void Feed(ExerciseSessionTracker tracker, PoseFrame frame, ref double t, int count, float knee, float hip)
    {
      for (var i = 0; i < count; i++)
      {
        t += 1 / Fps;
        frame.Timestamp = t;
        SetLeg(frame, knee, hip);
        tracker.Update(frame);
      }
    }

    [Test]
    public void Violation_IsNotCountedAcrossATrackingGap()
    {
      var tracker = new ExerciseSessionTracker(AnyPhaseSquat(0.4f));
      var frame = TestPoses.Visible();
      var t = 0.0;
      Feed(tracker, frame, ref t, 5, 170, 120);
      Feed(tracker, frame, ref t, 3, 170, 40); // 0.1 s out of range: too short to be a fault
      t += 5; // out of view
      Feed(tracker, frame, ref t, 1, 170, 40);

      Assert.That(tracker.ActiveCue, Is.Null, "the 5 s out of view isn't time spent in bad form");
      Assert.That(tracker.FaultCounts, Is.Empty);
    }

    [Test]
    public void PositionDebounce_IsNotCompletedByATrackingGap()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.HoldLike()));
      var frame = TestPoses.Visible();
      var t = 0.0;
      Feed(tracker, frame, ref t, 1, 175, 175);
      t += 5;
      Feed(tracker, frame, ref t, 1, 175, 175);

      Assert.That(tracker.InPosition, Is.False, "two frames 5 s apart aren't 0.3 s in position");
    }

    [Test]
    public void PausedTime_IsNotPartOfTheRepDuration()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      var frame = TestPoses.Visible();
      var t = 0.0;
      Feed(tracker, frame, ref t, 10, 170, 120);
      Feed(tracker, frame, ref t, 20, 80, 120);
      t += 20; // paused at the bottom; the session screen sends one no-pose frame on resume
      frame.HasPose = false;
      tracker.Update(frame);
      frame.HasPose = true;
      Feed(tracker, frame, ref t, 15, 170, 120);

      Assert.That(tracker.Reps, Is.EqualTo(1));
      Assert.That(tracker.RepRecords[0].Duration, Is.LessThan(2f));
    }

    [Test]
    public void PausedTime_DoesNotLetAJitterPassTheMinimumRepTime()
    {
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(TestConfigs.SquatLike()));
      var frame = TestPoses.Visible();
      var t = 0.0;
      Feed(tracker, frame, ref t, 10, 170, 120);
      Feed(tracker, frame, ref t, 3, 80, 120); // 0.1 s down...
      t += 10;
      Feed(tracker, frame, ref t, 4, 170, 120); // ...and back up: far under minRepSeconds (0.5 s) of movement

      Assert.That(tracker.Reps, Is.EqualTo(0));
    }

    [Test]
    public void GatedMiss_NamesTheMissingCondition_EvenWhenThePeakIsOneFrame()
    {
      var config = TestConfigs.SquatLike();
      config.formRules = new FormRule[0];
      config.rep.peakChecks = new[] { new RangeCheck { metric = TestConfigs.Hip(), min = 50, max = 180, cue = "Lift your chest at the bottom" } };
      var tracker = new ExerciseSessionTracker(TestConfigs.Compile(config));
      var events = new List<TrackerEvent>();
      tracker.EventRaised += events.Add;
      var frame = TestPoses.Visible();
      var t = 0.0;
      Feed(tracker, frame, ref t, 10, 170, 120);
      Feed(tracker, frame, ref t, 3, 130, 120);
      Feed(tracker, frame, ref t, 2, 80, 40); // smoothed, only the second frame reaches the peak zone
      Feed(tracker, frame, ref t, 12, 170, 120);

      Assert.That(tracker.Reps, Is.EqualTo(0));
      var misses = events.Where(e => e.Kind == TrackerEventKind.PartialRep).Select(e => e.Message);
      Assert.That(string.Join(" | ", misses), Is.EqualTo("Lift your chest at the bottom"));
    }

    [Test]
    public void ShippedConfigs_RunOverAStreamWithoutThrowing()
    {
      foreach (var exercise in TestCatalog.LoadAll())
      {
        var tracker = new ExerciseSessionTracker(exercise);
        Assert.DoesNotThrow(() => Run(tracker, 3, (f, t) =>
        {
          SetLeg(f, Wave(t, 1.5, 170, 80), Wave(t, 1.5, 170, 60));
          SetLeg(f, Wave(t, 1.5, 170, 80), Wave(t, 1.5, 170, 60), right: true);
          f.HasScreen = false;
        }), exercise.Id);
      }
    }
  }
}
