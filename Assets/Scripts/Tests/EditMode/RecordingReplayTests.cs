using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  /// <summary>
  ///   Replays landmark recordings made with the in-app debug recorder (see LandmarkRecording).
  ///   Labelled .rlrec recordings (expectedReps >= 0) in Assets/Scripts/Tests/EditMode/Recordings/
  ///   each become a test: reps must match ±1 and every expectedFaults entry must be flagged.
  /// </summary>
  public class RecordingReplayTests
  {
    private static string RecordingsDir => Path.Combine(Application.dataPath, "Scripts", "Tests", "EditMode", "Recordings");

    private static IEnumerable<TestCaseData> LabelledRecordings()
    {
      var files = Directory.Exists(RecordingsDir)
        ? Directory.GetFiles(RecordingsDir, "*" + LandmarkRecording.Extension).OrderBy(p => p).ToArray()
        : Array.Empty<string>();
      if (files.Length == 0)
      {
        // An empty source would make NUnit report the test as not runnable.
        yield return new TestCaseData((object)null).SetName("Replay_NoRecordingsYet");
        yield break;
      }
      foreach (var path in files)
      {
        yield return new TestCaseData(path).SetName("Replay_" + Path.GetFileNameWithoutExtension(path));
      }
    }

    [TestCaseSource(nameof(LabelledRecordings))]
    public void RecordedSession_CountsAndFlagsAsLabelled(string path)
    {
      if (path == null)
      {
        Assert.Ignore("No recordings yet. See Recordings/README.txt.");
      }
      var recording = LandmarkRecording.LoadFile(path);
      if (!recording.IsLabelled)
      {
        Assert.Ignore("Not labelled: set the expected count in RehabLens > Label Recordings.");
      }
      var exercise = TestCatalog.LoadAll().FirstOrDefault(e => e.Id == recording.exerciseId);
      Assert.That(exercise, Is.Not.Null, $"Unknown exercise '{recording.exerciseId}'");

      var tracker = recording.Replay(exercise);
      var counted = exercise.Mode == ExerciseMode.Hold ? Mathf.FloorToInt(tracker.HoldSeconds) : tracker.Reps;
      Assert.That(counted, Is.InRange(recording.expectedReps - 1, recording.expectedReps + 1),
        $"{Path.GetFileName(path)}: {(exercise.Mode == ExerciseMode.Hold ? "held seconds" : "reps")}");
      foreach (var fault in recording.expectedFaults ?? Array.Empty<string>())
      {
        Assert.That(tracker.FaultCounts.Keys.Any(k => k.IndexOf(fault, StringComparison.OrdinalIgnoreCase) >= 0),
          $"{Path.GetFileName(path)}: expected fault containing '{fault}'. Flagged: {string.Join(" | ", tracker.FaultCounts.Keys)}");
      }
    }

    [Test]
    public void Recording_RoundTripsThroughRlrec_AndReplaysIdentically()
    {
      var squat = TestCatalog.LoadAll().First(e => e.Id == "squat");
      var live = new ExerciseSessionTracker(squat);
      var recording = new LandmarkRecording { exerciseId = "squat", expectedReps = 3, expectedFaults = new[] { "knees out" }, notes = "ünïcødé, \"quotes\"" };
      var frame = TestPoses.Visible();
      for (var i = 0; i <= 7.2 * 30; i++)
      {
        var t = i / 30.0;
        frame.Timestamp = t;
        var knee = t < 1 ? 175f : 130f + 45f * Mathf.Cos((float)(Math.PI * (t - 1)));
        SetSquatFrame(frame, knee);
        if (i == 60)
        {
          frame.HasPose = false; // a dropped detection must survive the round trip too
        }
        live.Update(frame);
        recording.Add(frame);
        frame.HasPose = true;
      }

      var path = Path.Combine(Path.GetTempPath(), "rehablens_test_" + Guid.NewGuid().ToString("N") + LandmarkRecording.Extension);
      try
      {
        recording.Save(path);
        var loaded = LandmarkRecording.LoadFile(path);
        Assert.That(loaded.frames.Count, Is.EqualTo(recording.frames.Count));
        Assert.That(loaded.frames[60].hasPose, Is.False);
        Assert.That(loaded.frames[100].hasScreen, Is.True);
        Assert.That(loaded.expectedReps, Is.EqualTo(3));
        Assert.That(loaded.expectedFaults, Is.EqualTo(new[] { "knees out" }));
        Assert.That(loaded.notes, Is.EqualTo(recording.notes));
        Assert.That(loaded.frames[100].w, Is.EqualTo(recording.frames[100].w));
        var replayed = loaded.Replay(squat);
        Assert.That(live.Reps, Is.EqualTo(3));
        Assert.That(replayed.Reps, Is.EqualTo(live.Reps));
        Assert.That(replayed.GoodReps, Is.EqualTo(live.GoodReps));
        Assert.That(replayed.RepRecords.Select(r => r.Duration), Is.EqualTo(live.RepRecords.Select(r => r.Duration)).Within(1e-4f));
      }
      finally
      {
        File.Delete(path);
      }
    }

    [Test]
    public void FrameWithoutScreenPositions_RoundTrips()
    {
      var frame = TestPoses.Visible();
      frame.HasScreen = false;
      frame.Timestamp = 1.25;
      var recording = new LandmarkRecording { exerciseId = "plank" };
      recording.Add(frame);
      using var stream = new MemoryStream();
      recording.Write(stream);
      stream.Position = 0;
      var loaded = LandmarkRecording.Read(stream);
      Assert.That(loaded.frames.Single().hasScreen, Is.False);
      Assert.That(loaded.frames.Single().t, Is.EqualTo(1.25));
      Assert.That(loaded.IsLabelled, Is.False);
    }

    [Test]
    public void NotARecording_IsRejected()
    {
      using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{ \"frames\": [] }"));
      Assert.Throws<InvalidDataException>(() => LandmarkRecording.Read(stream));
    }

    private static void SetSquatFrame(PoseFrame frame, float kneeDegrees)
    {
      frame.HasScreen = true;
      foreach (var right in new[] { false, true })
      {
        PoseLandmark L(PoseLandmark l) => right ? PoseLandmarks.Mirror(l) : l;
        var x = right ? 0.15f : -0.15f;
        TestPoses.SetAngle(frame, L(PoseLandmark.LeftHip), L(PoseLandmark.LeftKnee), L(PoseLandmark.LeftAnkle), kneeDegrees, new Vector3(x, 0f, 0f));
        var sx = right ? 600f : 400f;
        frame.Screen[(int)L(PoseLandmark.LeftHip)] = new Vector2(sx, 800f);
        frame.Screen[(int)L(PoseLandmark.LeftShoulder)] = new Vector2(sx, 1100f);
      }
    }
  }
}
