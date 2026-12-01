using System;
using System.Globalization;
using System.Linq;

namespace RehabLens.Core
{
  public static class SessionStatus
  {
    public const string Completed = "completed";
    public const string StoppedEarly = "stopped_early";
  }

  public class SessionErrorCount
  {
    public string message;
    public int count;
  }

  /// <summary>One counted rep inside a stored session.</summary>
  public class SessionRepEntry
  {
    public int index;
    /// <summary>-1 = both/combined, 0 = left, 1 = right.</summary>
    public int side;
    /// <summary>Seconds from the session start when the movement began.</summary>
    public float time;
    public float duration;
    /// <summary>0-100: share of the rep's frames with no fault active.</summary>
    public float formScore;
    public string[] faults = Array.Empty<string>();
    /// <summary>Range of the primary metric during the rep (degrees for angle exercises); NaN = not measured.</summary>
    public float minAngle = float.NaN;
    public float maxAngle = float.NaN;
  }

  /// <summary>
  ///   One stored session (see Storage.HistoryRepository for the SQLite schema). Form % follows the
  ///   single definition in ExerciseSessionTracker: clean reps / counted reps, or good-form hold
  ///   time / time in position.
  /// </summary>
  public class SessionRecord
  {
    public string sessionId;
    public string exerciseId;
    public string exerciseName;
    /// <summary>"Reps" or "Hold".</summary>
    public string mode;
    /// <summary>ISO 8601 UTC ("o" format); sorts chronologically as text.</summary>
    public string startTime;
    public string endTime;
    /// <summary><see cref="SessionStatus" />: "completed" (target reached) or "stopped_early".</summary>
    public string status;
    public int targetReps;
    public float targetSeconds;
    public int completedReps;
    public int goodReps;
    public int partialReps;
    /// <summary>Hold timer (good-form seconds) for Hold exercises.</summary>
    public float heldSeconds;
    public float timeInPositionSeconds;
    public float durationSec;
    public float formPercent;
    public SessionRepEntry[] reps = Array.Empty<SessionRepEntry>();
    /// <summary>Most frequent first.</summary>
    public SessionErrorCount[] faultCounts = Array.Empty<SessionErrorCount>();
    /// <summary>"rear" or "front".</summary>
    public string camera;
    public string appVersion;

    public bool IsHold => mode == nameof(ExerciseMode.Hold);

    public bool IsCompleted => status == SessionStatus.Completed;

    public DateTime StartLocal => ParseLocal(startTime);

    /// <summary>The number the session is judged on: reps, or seconds held in good form.</summary>
    public float Score => IsHold ? heldSeconds : completedReps;

    public float AverageRepSeconds => reps != null && reps.Length > 0 ? reps.Average(r => r.duration) : 0f;

    public static DateTime ParseLocal(string iso) =>
      DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime() : DateTime.MinValue;

    public static string ToIso(DateTime time) => time.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

    public static SessionRecord FromTracker(ExerciseSessionTracker tracker, string sessionId, DateTime startUtc, DateTime endUtc,
      double durationSeconds, string status, string camera, string appVersion)
    {
      var exercise = tracker.Exercise;
      return new SessionRecord
      {
        sessionId = sessionId,
        exerciseId = exercise.Id,
        exerciseName = exercise.DisplayName,
        mode = exercise.Mode.ToString(),
        startTime = ToIso(startUtc),
        endTime = ToIso(endUtc),
        status = status,
        targetReps = exercise.TargetReps,
        targetSeconds = exercise.TargetHoldSeconds,
        completedReps = tracker.Reps,
        goodReps = tracker.GoodReps,
        partialReps = tracker.PartialReps,
        heldSeconds = tracker.HoldSeconds,
        timeInPositionSeconds = tracker.TimeInPositionSeconds,
        durationSec = (float)durationSeconds,
        formPercent = tracker.AccuracyPercent,
        reps = tracker.RepRecords.Select(r => new SessionRepEntry
        {
          index = r.Index,
          side = r.Side,
          time = r.StartTime,
          duration = r.Duration,
          formScore = r.FormScore,
          faults = r.Faults ?? Array.Empty<string>(),
          minAngle = r.MinValue,
          maxAngle = r.MaxValue,
        }).ToArray(),
        faultCounts = tracker.FaultCounts
          .OrderByDescending(kv => kv.Value)
          .ThenBy(kv => kv.Key, StringComparer.Ordinal)
          .Select(kv => new SessionErrorCount { message = kv.Key, count = kv.Value })
          .ToArray(),
        camera = camera,
        appVersion = appVersion,
      };
    }
  }
}
