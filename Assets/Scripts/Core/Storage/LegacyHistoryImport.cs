using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RehabLens.Core.Storage
{
  /// <summary>
  ///   One-time migration of the old session_history.json (schema 1 or 2, used until 2026-10-22)
  ///   into the SQLite history. This is the only place the app still reads JSON: once imported, the
  ///   file is renamed to *.imported so it is never read again, and nothing writes JSON any more.
  ///   An unreadable file is renamed to *.unreadable and left for manual recovery.
  /// </summary>
  public static class LegacyHistoryImport
  {
    public const string LegacyFileName = "session_history.json";

    [Serializable]
    private class VersionProbe
    {
      public int schemaVersion;
    }

    [Serializable]
    private class V2File
    {
      public List<V2Record> sessions = new List<V2Record>();
    }

    [Serializable]
    private class V2Rep
    {
      public int index;
      public int side;
      public float time;
      public float duration;
      public float formScore;
      public string[] faults;
      public float minAngle;
      public float maxAngle;
    }

    [Serializable]
    private class V2Record
    {
      public string sessionId;
      public string exerciseId;
      public string exerciseName;
      public string mode;
      public string startTime;
      public string endTime;
      public string status;
      public int targetReps;
      public float targetSeconds;
      public int completedReps;
      public int goodReps;
      public int partialReps;
      public float heldSeconds;
      public float timeInPositionSeconds;
      public float durationSec;
      public float formPercent;
      public V2Rep[] reps;
      public ErrorCount[] faultCounts;
      public string camera;
      public string appVersion;
    }

    [Serializable]
    private class ErrorCount
    {
      public string message;
      public int count;
    }

    [Serializable]
    private class V1File
    {
      public List<V1Record> sessions = new List<V1Record>();
    }

    [Serializable]
    private class V1Record
    {
      public string id;
      public string exerciseId;
      public string exerciseName;
      public string mode;
      public string startedAtUtc;
      public float durationSeconds;
      public int reps;
      public int goodReps;
      public int partialReps;
      public int targetReps;
      public float holdSeconds;
      public float goodHoldSeconds;
      public float targetHoldSeconds;
      public float accuracyPercent;
      public bool reachedTarget;
      public ErrorCount[] errors;
    }

    /// <summary>
    ///   Imports <paramref name="jsonPath" /> (or the .tmp left by an interrupted save) into
    ///   <paramref name="repository" /> if it exists. Returns the number of sessions imported.
    /// </summary>
    public static int ImportIfPresent(HistoryRepository repository, string jsonPath)
    {
      var source = File.Exists(jsonPath) ? jsonPath : File.Exists(jsonPath + ".tmp") ? jsonPath + ".tmp" : null;
      if (source == null)
      {
        return 0;
      }

      List<SessionRecord> sessions;
      try
      {
        sessions = Parse(File.ReadAllText(source));
      }
      catch (ArgumentException e)
      {
        Debug.LogWarning($"[LegacyHistoryImport] {source} could not be parsed ({e.Message}); renamed to .unreadable, nothing imported.");
        MoveAside(source, ".unreadable");
        return 0;
      }

      // Sessions already in the database (a re-run after a crash) are updated, not duplicated.
      repository.UpsertAll(sessions);
      MoveAside(source, ".imported");
      Debug.Log($"[LegacyHistoryImport] Imported {sessions.Count} sessions from {source}.");
      return sessions.Count;
    }

    private static void MoveAside(string path, string suffix)
    {
      var target = path + suffix;
      if (File.Exists(target))
      {
        target += "-" + DateTime.UtcNow.Ticks;
      }
      File.Move(path, target);
    }

    internal static List<SessionRecord> Parse(string json)
    {
      var probe = JsonUtility.FromJson<VersionProbe>(json);
      if (probe == null)
      {
        return new List<SessionRecord>();
      }
      if (probe.schemaVersion >= 2)
      {
        var file = JsonUtility.FromJson<V2File>(json);
        return file?.sessions?.Where(r => r != null && !string.IsNullOrEmpty(r.sessionId)).Select(FromV2).ToList() ?? new List<SessionRecord>();
      }
      var legacy = JsonUtility.FromJson<V1File>(json);
      return legacy?.sessions?.Where(r => r != null).Select(FromV1).ToList() ?? new List<SessionRecord>();
    }

    private static SessionErrorCount[] Counts(ErrorCount[] counts) =>
      (counts ?? Array.Empty<ErrorCount>()).Select(c => new SessionErrorCount { message = c.message, count = c.count }).ToArray();

    private static SessionRecord FromV2(V2Record r) => new SessionRecord
    {
      sessionId = r.sessionId,
      exerciseId = r.exerciseId,
      exerciseName = r.exerciseName,
      mode = r.mode,
      startTime = r.startTime,
      endTime = r.endTime,
      status = r.status,
      targetReps = r.targetReps,
      targetSeconds = r.targetSeconds,
      completedReps = r.completedReps,
      goodReps = r.goodReps,
      partialReps = r.partialReps,
      heldSeconds = r.heldSeconds,
      timeInPositionSeconds = r.timeInPositionSeconds,
      durationSec = r.durationSec,
      formPercent = r.formPercent,
      reps = (r.reps ?? Array.Empty<V2Rep>()).Select(e => new SessionRepEntry
      {
        index = e.index,
        side = e.side,
        time = e.time,
        duration = e.duration,
        formScore = e.formScore,
        faults = e.faults ?? Array.Empty<string>(),
        // The JSON store wrote an unmeasured range as 0/0.
        minAngle = e.minAngle == 0f && e.maxAngle == 0f ? float.NaN : e.minAngle,
        maxAngle = e.minAngle == 0f && e.maxAngle == 0f ? float.NaN : e.maxAngle,
      }).ToArray(),
      faultCounts = Counts(r.faultCounts),
      camera = r.camera,
      appVersion = r.appVersion,
    };

    private static SessionRecord FromV1(V1Record r)
    {
      var start = SessionRecord.ParseLocal(r.startedAtUtc);
      var isHold = r.mode == nameof(ExerciseMode.Hold);
      return new SessionRecord
      {
        sessionId = string.IsNullOrEmpty(r.id) ? Guid.NewGuid().ToString("N") : r.id,
        exerciseId = r.exerciseId,
        exerciseName = r.exerciseName,
        mode = r.mode,
        startTime = r.startedAtUtc,
        endTime = start == DateTime.MinValue ? r.startedAtUtc : SessionRecord.ToIso(start.AddSeconds(r.durationSeconds)),
        status = r.reachedTarget ? SessionStatus.Completed : SessionStatus.StoppedEarly,
        targetReps = r.targetReps,
        targetSeconds = r.targetHoldSeconds,
        completedReps = r.reps,
        goodReps = r.goodReps,
        partialReps = r.partialReps,
        // v1 stored all time in position as holdSeconds and good-form time separately.
        heldSeconds = isHold ? r.goodHoldSeconds : 0f,
        timeInPositionSeconds = isHold ? r.holdSeconds : 0f,
        durationSec = r.durationSeconds,
        formPercent = r.accuracyPercent,
        faultCounts = Counts(r.errors),
        camera = "rear",
        appVersion = "",
      };
    }
  }
}
