using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RehabLens.Core.Storage
{
  /// <summary>
  ///   Session history in a SQLite database under Application.persistentDataPath.
  ///   Tables: sessions (one row per session, keyed by sessionId), reps (per-rep detail),
  ///   rep_faults (the cues flagged during each rep), fault_counts (per-session tallies) and
  ///   schema_version. Migrations run in order inside a transaction on open; add new ones to the
  ///   end of <see cref="Migrations" />, never edit an old one.
  ///   WAL journal: a crash or kill mid-write can't corrupt the history. Every write is one
  ///   transaction, and saving the same sessionId again (on pause, then on finish) updates it.
  /// </summary>
  public sealed class HistoryRepository : IDisposable
  {
    public const string DefaultFileName = "rehablens_history.db";

    private const int SqliteCorrupt = 11;
    private const int SqliteNotADatabase = 26;

    private static readonly Action<SqliteConnection>[] Migrations =
    {
      // 1: initial schema (2026-10-22).
      db =>
      {
        db.Execute(@"CREATE TABLE sessions (
          id TEXT PRIMARY KEY,
          exercise_id TEXT NOT NULL,
          exercise_name TEXT NOT NULL,
          mode TEXT NOT NULL,
          start_time TEXT NOT NULL,
          end_time TEXT NOT NULL,
          status TEXT NOT NULL,
          target_reps INTEGER NOT NULL DEFAULT 0,
          target_seconds REAL NOT NULL DEFAULT 0,
          completed_reps INTEGER NOT NULL DEFAULT 0,
          good_reps INTEGER NOT NULL DEFAULT 0,
          partial_reps INTEGER NOT NULL DEFAULT 0,
          held_seconds REAL NOT NULL DEFAULT 0,
          time_in_position REAL NOT NULL DEFAULT 0,
          duration_sec REAL NOT NULL DEFAULT 0,
          form_percent REAL NOT NULL DEFAULT 0,
          camera TEXT,
          app_version TEXT)");
        db.Execute("CREATE INDEX sessions_by_start ON sessions(start_time)");
        db.Execute("CREATE INDEX sessions_by_exercise ON sessions(exercise_id, start_time)");
        db.Execute(@"CREATE TABLE reps (
          session_id TEXT NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
          pos INTEGER NOT NULL,
          rep_index INTEGER NOT NULL,
          side INTEGER NOT NULL,
          time REAL NOT NULL,
          duration REAL NOT NULL,
          form_score REAL NOT NULL,
          min_value REAL,
          max_value REAL,
          PRIMARY KEY (session_id, pos))");
        db.Execute(@"CREATE TABLE rep_faults (
          session_id TEXT NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
          pos INTEGER NOT NULL,
          ord INTEGER NOT NULL,
          message TEXT NOT NULL,
          PRIMARY KEY (session_id, pos, ord))");
        db.Execute(@"CREATE TABLE fault_counts (
          session_id TEXT NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
          ord INTEGER NOT NULL,
          message TEXT NOT NULL,
          count INTEGER NOT NULL,
          PRIMARY KEY (session_id, ord))");
      },
    };

    private const string SessionColumns = "id, exercise_id, exercise_name, mode, start_time, end_time, status, target_reps, target_seconds, "
      + "completed_reps, good_reps, partial_reps, held_seconds, time_in_position, duration_sec, form_percent, camera, app_version";

    private readonly SqliteConnection _db;

    public HistoryRepository(string path)
    {
      FilePath = path ?? throw new ArgumentNullException(nameof(path));
      var directory = Path.GetDirectoryName(path);
      if (!string.IsNullOrEmpty(directory))
      {
        Directory.CreateDirectory(directory);
      }
      try
      {
        _db = OpenAndMigrate(path);
      }
      catch (SqliteException e) when (e.Code == SqliteCorrupt || e.Code == SqliteNotADatabase)
      {
        // Never overwrite an unreadable file: move it aside (with its WAL) and start a new history.
        var aside = path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        Debug.LogWarning($"[HistoryRepository] {path} is unreadable ({e.Message}); moved it to {aside} and starting a new history.");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
          if (File.Exists(path + suffix))
          {
            File.Move(path + suffix, aside + suffix);
          }
        }
        RecoveredFromCorruption = true;
        _db = OpenAndMigrate(path);
      }
    }

    public string FilePath { get; }

    /// <summary>True when the previous database was unreadable and was moved aside on open.</summary>
    public bool RecoveredFromCorruption { get; }

    public static int CurrentSchemaVersion => Migrations.Length;

    public int SchemaVersion => Convert.ToInt32(_db.Scalar("SELECT version FROM schema_version"), CultureInfo.InvariantCulture);

    private static SqliteConnection OpenAndMigrate(string path)
    {
      var db = new SqliteConnection(path);
      try
      {
        db.Execute("PRAGMA journal_mode=WAL");
        db.Execute("PRAGMA synchronous=NORMAL");
        db.Execute("PRAGMA foreign_keys=ON");
        db.Execute("CREATE TABLE IF NOT EXISTS schema_version (version INTEGER NOT NULL)");
        if (db.Scalar("SELECT COUNT(*) FROM schema_version") is long n && n == 0)
        {
          db.Execute("INSERT INTO schema_version (version) VALUES (0)");
        }
        var version = Convert.ToInt32(db.Scalar("SELECT version FROM schema_version"), CultureInfo.InvariantCulture);
        if (version > Migrations.Length)
        {
          throw new InvalidOperationException($"History database schema {version} is newer than this app ({Migrations.Length}); update the app.");
        }
        for (var v = version; v < Migrations.Length; v++)
        {
          var migration = Migrations[v];
          var next = v + 1;
          db.InTransaction(() =>
          {
            migration(db);
            db.Execute("UPDATE schema_version SET version = ?", next);
          });
        }
        return db;
      }
      catch
      {
        db.Dispose();
        throw;
      }
    }

    public int Count => Convert.ToInt32(_db.Scalar("SELECT COUNT(*) FROM sessions"), CultureInfo.InvariantCulture);

    /// <summary>Adds the session, or replaces the stored one (and its reps/faults) with the same sessionId.</summary>
    public void Upsert(SessionRecord record) => UpsertAll(new[] { record });

    public void UpsertAll(IEnumerable<SessionRecord> records)
    {
      var list = records.ToList();
      foreach (var record in list)
      {
        if (record == null || string.IsNullOrEmpty(record.sessionId))
        {
          throw new ArgumentException("A session needs a sessionId", nameof(records));
        }
      }
      _db.InTransaction(() =>
      {
        using var session = _db.Prepare($"INSERT INTO sessions ({SessionColumns}) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?) "
          + "ON CONFLICT(id) DO UPDATE SET exercise_id=excluded.exercise_id, exercise_name=excluded.exercise_name, mode=excluded.mode, "
          + "start_time=excluded.start_time, end_time=excluded.end_time, status=excluded.status, target_reps=excluded.target_reps, "
          + "target_seconds=excluded.target_seconds, completed_reps=excluded.completed_reps, good_reps=excluded.good_reps, "
          + "partial_reps=excluded.partial_reps, held_seconds=excluded.held_seconds, time_in_position=excluded.time_in_position, "
          + "duration_sec=excluded.duration_sec, form_percent=excluded.form_percent, camera=excluded.camera, app_version=excluded.app_version");
        using var clearReps = _db.Prepare("DELETE FROM reps WHERE session_id = ?");
        using var clearRepFaults = _db.Prepare("DELETE FROM rep_faults WHERE session_id = ?");
        using var clearCounts = _db.Prepare("DELETE FROM fault_counts WHERE session_id = ?");
        using var rep = _db.Prepare("INSERT INTO reps (session_id, pos, rep_index, side, time, duration, form_score, min_value, max_value) VALUES (?,?,?,?,?,?,?,?,?)");
        using var repFault = _db.Prepare("INSERT INTO rep_faults (session_id, pos, ord, message) VALUES (?,?,?,?)");
        using var count = _db.Prepare("INSERT INTO fault_counts (session_id, ord, message, count) VALUES (?,?,?,?)");
        foreach (var r in list)
        {
          session.Run(r.sessionId, r.exerciseId ?? "", r.exerciseName ?? "", r.mode ?? "", r.startTime ?? "", r.endTime ?? r.startTime ?? "",
            r.status ?? SessionStatus.StoppedEarly, r.targetReps, r.targetSeconds, r.completedReps, r.goodReps, r.partialReps,
            r.heldSeconds, r.timeInPositionSeconds, r.durationSec, r.formPercent, r.camera, r.appVersion);
          clearRepFaults.Run(r.sessionId);
          clearReps.Run(r.sessionId);
          clearCounts.Run(r.sessionId);
          var reps = r.reps ?? Array.Empty<SessionRepEntry>();
          for (var pos = 0; pos < reps.Length; pos++)
          {
            var e = reps[pos];
            rep.Run(r.sessionId, pos, e.index, e.side, e.time, e.duration, e.formScore, e.minAngle, e.maxAngle);
            var faults = e.faults ?? Array.Empty<string>();
            for (var k = 0; k < faults.Length; k++)
            {
              repFault.Run(r.sessionId, pos, k, faults[k] ?? "");
            }
          }
          var counts = r.faultCounts ?? Array.Empty<SessionErrorCount>();
          for (var k = 0; k < counts.Length; k++)
          {
            count.Run(r.sessionId, k, counts[k].message ?? "", counts[k].count);
          }
        }
      });
    }

    /// <summary>All sessions, oldest first.</summary>
    public List<SessionRecord> LoadAll() => Load(null);

    /// <summary>One session, or null.</summary>
    public SessionRecord Find(string sessionId) => string.IsNullOrEmpty(sessionId) ? null : Load(sessionId).FirstOrDefault();

    private List<SessionRecord> Load(string onlyId)
    {
      var where = onlyId == null ? "" : " WHERE id = ?";
      var childWhere = onlyId == null ? "" : " WHERE session_id = ?";
      var args = onlyId == null ? Array.Empty<object>() : new object[] { onlyId };

      var sessions = new List<SessionRecord>();
      var byId = new Dictionary<string, SessionRecord>();
      using (var s = _db.Prepare($"SELECT {SessionColumns} FROM sessions{where} ORDER BY start_time, id"))
      {
        s.Bind(args);
        while (s.Step())
        {
          var r = new SessionRecord
          {
            sessionId = s.Text(0),
            exerciseId = s.Text(1),
            exerciseName = s.Text(2),
            mode = s.Text(3),
            startTime = s.Text(4),
            endTime = s.Text(5),
            status = s.Text(6),
            targetReps = s.Int(7),
            targetSeconds = s.Float(8),
            completedReps = s.Int(9),
            goodReps = s.Int(10),
            partialReps = s.Int(11),
            heldSeconds = s.Float(12),
            timeInPositionSeconds = s.Float(13),
            durationSec = s.Float(14),
            formPercent = s.Float(15),
            camera = s.Text(16),
            appVersion = s.Text(17),
          };
          sessions.Add(r);
          byId[r.sessionId] = r;
        }
      }

      var reps = new Dictionary<string, List<SessionRepEntry>>();
      var faults = new Dictionary<(string, int), List<string>>();
      using (var s = _db.Prepare($"SELECT session_id, pos, ord, message FROM rep_faults{childWhere} ORDER BY session_id, pos, ord"))
      {
        s.Bind(args);
        while (s.Step())
        {
          var key = (s.Text(0), s.Int(1));
          if (!faults.TryGetValue(key, out var list))
          {
            faults[key] = list = new List<string>();
          }
          list.Add(s.Text(3));
        }
      }
      using (var s = _db.Prepare($"SELECT session_id, pos, rep_index, side, time, duration, form_score, min_value, max_value FROM reps{childWhere} ORDER BY session_id, pos"))
      {
        s.Bind(args);
        while (s.Step())
        {
          var id = s.Text(0);
          if (!reps.TryGetValue(id, out var list))
          {
            reps[id] = list = new List<SessionRepEntry>();
          }
          list.Add(new SessionRepEntry
          {
            index = s.Int(2),
            side = s.Int(3),
            time = s.Float(4),
            duration = s.Float(5),
            formScore = s.Float(6),
            minAngle = s.Float(7),
            maxAngle = s.Float(8),
            faults = faults.TryGetValue((id, s.Int(1)), out var f) ? f.ToArray() : Array.Empty<string>(),
          });
        }
      }
      var counts = new Dictionary<string, List<SessionErrorCount>>();
      using (var s = _db.Prepare($"SELECT session_id, message, count FROM fault_counts{childWhere} ORDER BY session_id, ord"))
      {
        s.Bind(args);
        while (s.Step())
        {
          var id = s.Text(0);
          if (!counts.TryGetValue(id, out var list))
          {
            counts[id] = list = new List<SessionErrorCount>();
          }
          list.Add(new SessionErrorCount { message = s.Text(1), count = s.Int(2) });
        }
      }

      foreach (var r in sessions)
      {
        r.reps = reps.TryGetValue(r.sessionId, out var rl) ? rl.ToArray() : Array.Empty<SessionRepEntry>();
        r.faultCounts = counts.TryGetValue(r.sessionId, out var cl) ? cl.ToArray() : Array.Empty<SessionErrorCount>();
      }
      return sessions;
    }

    public bool Delete(string sessionId)
    {
      var removed = false;
      _db.InTransaction(() =>
      {
        _db.Execute("DELETE FROM rep_faults WHERE session_id = ?", sessionId);
        _db.Execute("DELETE FROM reps WHERE session_id = ?", sessionId);
        _db.Execute("DELETE FROM fault_counts WHERE session_id = ?", sessionId);
        removed = _db.Execute("DELETE FROM sessions WHERE id = ?", sessionId) > 0;
      });
      return removed;
    }

    public void Clear()
    {
      _db.InTransaction(() =>
      {
        _db.Execute("DELETE FROM rep_faults");
        _db.Execute("DELETE FROM reps");
        _db.Execute("DELETE FROM fault_counts");
        _db.Execute("DELETE FROM sessions");
      });
    }

    public void Dispose() => _db?.Dispose();
  }
}
