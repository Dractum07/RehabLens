using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RehabLens.Core.Storage;
using UnityEngine;
using UnityEngine.TestTools;

namespace RehabLens.Core.Tests
{
  public class HistoryRepositoryTests
  {
    private string _dir;
    private HistoryRepository _repo;

    [SetUp]
    public void SetUp()
    {
      _dir = Path.Combine(Path.GetTempPath(), "RehabLensTests_" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
      _repo?.Dispose();
      _repo = null;
      if (Directory.Exists(_dir))
      {
        Directory.Delete(_dir, true);
      }
    }

    private HistoryRepository Open(string name = "h.db")
    {
      _repo?.Dispose();
      _repo = new HistoryRepository(Path.Combine(_dir, name));
      return _repo;
    }

    private static SessionRecord Record(string exercise, int reps, string id = null, int day = 8) => new SessionRecord
    {
      sessionId = id ?? Guid.NewGuid().ToString("N"),
      exerciseId = exercise,
      exerciseName = exercise,
      mode = "Reps",
      startTime = SessionRecord.ToIso(new DateTime(2026, 10, day, 9, 30, 0, DateTimeKind.Utc)),
      endTime = SessionRecord.ToIso(new DateTime(2026, 10, day, 9, 32, 0, DateTimeKind.Utc)),
      status = SessionStatus.Completed,
      targetReps = 10,
      completedReps = reps,
      goodReps = reps - 1,
      formPercent = 100f * (reps - 1) / reps,
      durationSec = 120f,
      reps = new[]
      {
        new SessionRepEntry { index = 1, side = -1, time = 1.5f, duration = 2f, formScore = 80f, faults = new[] { "Keep your chest up.", "Knees out" }, minAngle = 92f, maxAngle = 171f },
        new SessionRepEntry { index = 2, side = 0, time = 4f, duration = 2.5f, formScore = 100f },
      },
      faultCounts = new[] { new SessionErrorCount { message = "Keep your chest up.", count = 3 }, new SessionErrorCount { message = "Knees out", count = 1 } },
      camera = "rear",
      appVersion = "0.1.0",
    };

    [Test]
    public void NativeLibraryLoads()
    {
      Assert.That(SqliteConnection.LibraryVersion, Does.StartWith("3."));
    }

    [Test]
    public void NewDatabase_IsEmpty_AtTheCurrentSchema()
    {
      var repo = Open();
      Assert.That(repo.LoadAll(), Is.Empty);
      Assert.That(repo.Count, Is.EqualTo(0));
      Assert.That(repo.SchemaVersion, Is.EqualTo(HistoryRepository.CurrentSchemaVersion));
      Assert.That(repo.RecoveredFromCorruption, Is.False);
    }

    [Test]
    public void Upsert_RoundTripsEverything_InStartOrder()
    {
      Open().Upsert(Record("squat", 10, "b", day: 9));
      _repo.Upsert(Record("pushup", 5, "a", day: 8));

      var loaded = Open().LoadAll(); // reopened: really on disk
      Assert.That(loaded.Select(r => r.sessionId), Is.EqualTo(new[] { "a", "b" }));
      var squat = loaded[1];
      Assert.That(squat.completedReps, Is.EqualTo(10));
      Assert.That(squat.goodReps, Is.EqualTo(9));
      Assert.That(squat.formPercent, Is.EqualTo(90f).Within(1e-4f));
      Assert.That(squat.StartLocal, Is.EqualTo(new DateTime(2026, 10, 9, 9, 30, 0, DateTimeKind.Utc).ToLocalTime()));
      Assert.That(squat.reps, Has.Length.EqualTo(2));
      Assert.That(squat.reps[0].faults, Is.EqualTo(new[] { "Keep your chest up.", "Knees out" }));
      Assert.That(squat.reps[0].minAngle, Is.EqualTo(92f));
      Assert.That(squat.reps[1].faults, Is.Empty);
      Assert.That(squat.reps[1].side, Is.EqualTo(0));
      Assert.That(float.IsNaN(squat.reps[1].minAngle), "an unmeasured range stays NaN (stored as NULL)");
      Assert.That(squat.faultCounts.Select(c => c.message), Is.EqualTo(new[] { "Keep your chest up.", "Knees out" }), "order kept");
      Assert.That(squat.camera, Is.EqualTo("rear"));
      Assert.That(squat.appVersion, Is.EqualTo("0.1.0"));
      Assert.That(_repo.Find("a").exerciseId, Is.EqualTo("pushup"));
      Assert.That(_repo.Find("missing"), Is.Null);
    }

    [Test]
    public void Upsert_SameSessionId_UpdatesInsteadOfDuplicating()
    {
      var repo = Open();
      var snapshot = Record("squat", 3, "abc");
      snapshot.status = SessionStatus.StoppedEarly;
      snapshot.reps = snapshot.reps.Take(1).ToArray();
      repo.Upsert(snapshot);                       // saved when the app was paused mid-session
      repo.Upsert(Record("squat", 10, "abc"));     // the same session, finished later

      var loaded = repo.LoadAll();
      Assert.That(loaded, Has.Count.EqualTo(1));
      Assert.That(loaded[0].completedReps, Is.EqualTo(10));
      Assert.That(loaded[0].IsCompleted, Is.True);
      Assert.That(loaded[0].reps, Has.Length.EqualTo(2), "child rows replaced, not appended");
      Assert.That(loaded[0].faultCounts, Has.Length.EqualTo(2));
    }

    [Test]
    public void DeleteAndClear()
    {
      var repo = Open();
      repo.Upsert(Record("squat", 4, "a"));
      repo.Upsert(Record("lunge", 4, "b"));
      Assert.That(repo.Delete("a"), Is.True);
      Assert.That(repo.Delete("missing"), Is.False);
      Assert.That(repo.LoadAll().Select(r => r.sessionId), Is.EqualTo(new[] { "b" }));
      repo.Clear();
      Assert.That(repo.LoadAll(), Is.Empty);
      Assert.That(repo.Count, Is.EqualTo(0));
    }

    [Test]
    public void DeletedSession_CanBeRestored_ForUndo()
    {
      var repo = Open();
      repo.Upsert(Record("squat", 4, "a"));
      var deleted = repo.Find("a");
      repo.Delete("a");
      repo.Upsert(deleted);
      Assert.That(repo.Find("a").reps, Has.Length.EqualTo(2));
    }

    [Test]
    public void InvalidBatch_WritesNothing()
    {
      var repo = Open();
      repo.Upsert(Record("squat", 4, "a"));
      Assert.Throws<ArgumentException>(() => repo.UpsertAll(new[] { Record("lunge", 2, "b"), new SessionRecord() }));
      Assert.That(repo.LoadAll().Select(r => r.sessionId), Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void FailedTransaction_RollsBack_AndKeepsTheOriginalError()
    {
      Directory.CreateDirectory(_dir);
      using var db = new SqliteConnection(Path.Combine(_dir, "t.db"));
      db.Execute("CREATE TABLE t (x INTEGER)");
      var e = Assert.Throws<InvalidOperationException>(() => db.InTransaction(() =>
      {
        db.Execute("INSERT INTO t (x) VALUES (?)", 1);
        throw new InvalidOperationException("boom");
      }));
      Assert.That(e.Message, Is.EqualTo("boom"));
      Assert.That(db.Scalar("SELECT COUNT(*) FROM t"), Is.EqualTo(0L));
      // The connection is usable afterwards (no transaction left open).
      db.InTransaction(() => db.Execute("INSERT INTO t (x) VALUES (?)", 2));
      Assert.That(db.Scalar("SELECT COUNT(*) FROM t"), Is.EqualTo(1L));
    }

    [Test]
    public void UnicodeAndQuotes_SurviveTheNativeBoundary()
    {
      var repo = Open();
      var r = Record("squat", 4, "u");
      r.exerciseName = "Squats \"deep\" — ünïcødé ✓";
      repo.Upsert(r);
      Assert.That(Open().Find("u").exerciseName, Is.EqualTo(r.exerciseName));
    }

    [Test]
    public void CorruptDatabase_IsMovedAsideNotOverwritten()
    {
      Directory.CreateDirectory(_dir);
      var path = Path.Combine(_dir, "h.db");
      File.WriteAllText(path, "this is definitely not a sqlite database, it is just some text padding it out past the header size.....");

      LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("unreadable"));
      var repo = Open();
      Assert.That(repo.RecoveredFromCorruption, Is.True);
      Assert.That(repo.LoadAll(), Is.Empty);
      Assert.That(Directory.GetFiles(_dir, "h.db.corrupt-*"), Has.Length.EqualTo(1));
      repo.Upsert(Record("squat", 3));
      Assert.That(repo.Count, Is.EqualTo(1));
    }

    [Test]
    public void LegacyJsonV2_IsImportedOnce_ThenRenamed()
    {
      Directory.CreateDirectory(_dir);
      var json = Path.Combine(_dir, LegacyHistoryImport.LegacyFileName);
      File.WriteAllText(json, @"{ ""schemaVersion"": 2, ""sessions"": [
        { ""sessionId"": ""s1"", ""exerciseId"": ""squat"", ""exerciseName"": ""Squats"", ""mode"": ""Reps"",
          ""startTime"": ""2026-10-19T09:00:00.0000000Z"", ""endTime"": ""2026-10-19T09:02:00.0000000Z"", ""status"": ""completed"",
          ""targetReps"": 10, ""completedReps"": 10, ""goodReps"": 8, ""formPercent"": 80, ""durationSec"": 120,
          ""reps"": [ { ""index"": 1, ""side"": -1, ""time"": 1, ""duration"": 2, ""formScore"": 100, ""faults"": [], ""minAngle"": 0, ""maxAngle"": 0 },
                      { ""index"": 2, ""side"": -1, ""time"": 3, ""duration"": 2, ""formScore"": 50, ""faults"": [""Knees out""], ""minAngle"": 95, ""maxAngle"": 170 } ],
          ""faultCounts"": [ { ""message"": ""Knees out"", ""count"": 2 } ], ""camera"": ""front"", ""appVersion"": ""0.1"" } ] }");

      var repo = Open();
      Assert.That(LegacyHistoryImport.ImportIfPresent(repo, json), Is.EqualTo(1));
      Assert.That(File.Exists(json), Is.False);
      Assert.That(File.Exists(json + ".imported"), Is.True);
      Assert.That(LegacyHistoryImport.ImportIfPresent(repo, json), Is.EqualTo(0), "never imported twice");

      var s = repo.LoadAll().Single();
      Assert.That(s.goodReps, Is.EqualTo(8));
      Assert.That(s.camera, Is.EqualTo("front"));
      Assert.That(s.reps[1].faults.Single(), Is.EqualTo("Knees out"));
      Assert.That(float.IsNaN(s.reps[0].minAngle), "JSON's 0/0 placeholder becomes 'not measured'");
      Assert.That(s.reps[1].maxAngle, Is.EqualTo(170f));
    }

    [Test]
    public void LegacyJsonV1_IsMigratedOnImport()
    {
      Directory.CreateDirectory(_dir);
      var json = Path.Combine(_dir, LegacyHistoryImport.LegacyFileName);
      File.WriteAllText(json, @"{ ""version"": 1, ""sessions"": [
        { ""id"": ""old1"", ""exerciseId"": ""squat"", ""exerciseName"": ""Squats"", ""mode"": ""Reps"",
          ""startedAtUtc"": ""2026-10-08T13:22:00.0000000Z"", ""durationSeconds"": 133, ""reps"": 2, ""goodReps"": 1,
          ""partialReps"": 3, ""targetReps"": 10, ""accuracyPercent"": 50, ""reachedTarget"": false,
          ""errors"": [ { ""message"": ""Push your knees out, in line with your toes."", ""count"": 2 } ] },
        { ""id"": ""old2"", ""exerciseId"": ""plank"", ""exerciseName"": ""Plank"", ""mode"": ""Hold"",
          ""startedAtUtc"": ""2026-10-08T14:00:00.0000000Z"", ""durationSeconds"": 40, ""holdSeconds"": 32, ""goodHoldSeconds"": 30,
          ""targetHoldSeconds"": 30, ""accuracyPercent"": 93.75, ""reachedTarget"": true, ""errors"": [] } ] }");

      var repo = Open();
      Assert.That(LegacyHistoryImport.ImportIfPresent(repo, json), Is.EqualTo(2));
      var loaded = repo.LoadAll();
      var squat = loaded[0];
      Assert.That(squat.sessionId, Is.EqualTo("old1"));
      Assert.That(squat.status, Is.EqualTo(SessionStatus.StoppedEarly));
      Assert.That(squat.faultCounts.Single().count, Is.EqualTo(2));
      Assert.That(SessionRecord.ParseLocal(squat.endTime) - SessionRecord.ParseLocal(squat.startTime), Is.EqualTo(TimeSpan.FromSeconds(133)));
      var plank = loaded[1];
      Assert.That(plank.IsCompleted, Is.True);
      Assert.That(plank.heldSeconds, Is.EqualTo(30f));
      Assert.That(plank.timeInPositionSeconds, Is.EqualTo(32f));
    }

    [Test]
    public void LegacyJson_Unreadable_IsLeftAsideAndNothingImported()
    {
      Directory.CreateDirectory(_dir);
      var json = Path.Combine(_dir, LegacyHistoryImport.LegacyFileName);
      File.WriteAllText(json, "{ this is not json");
      LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("could not be parsed"));
      Assert.That(LegacyHistoryImport.ImportIfPresent(Open(), json), Is.EqualTo(0));
      Assert.That(File.Exists(json + ".unreadable"), Is.True);
    }

    [Test]
    public void FromTracker_CopiesTalliesAndRepRecords()
    {
      var exercise = TestCatalog.LoadAll().First(e => e.Id == "squat");
      var tracker = new ExerciseSessionTracker(exercise);
      var start = new DateTime(2026, 10, 8, 10, 0, 0, DateTimeKind.Utc);
      var record = SessionRecord.FromTracker(tracker, "s1", start, start.AddSeconds(42.5), 42.5, SessionStatus.StoppedEarly, "front", "1.2.3");
      Assert.That(record.sessionId, Is.EqualTo("s1"));
      Assert.That(record.exerciseName, Is.EqualTo("Squats"));
      Assert.That(record.targetReps, Is.EqualTo(exercise.TargetReps));
      Assert.That(record.durationSec, Is.EqualTo(42.5f));
      Assert.That(record.status, Is.EqualTo(SessionStatus.StoppedEarly));
      Assert.That(record.camera, Is.EqualTo("front"));
      Assert.That(record.appVersion, Is.EqualTo("1.2.3"));
      Assert.That(record.reps, Is.Empty);
      Assert.That(record.startTime, Does.StartWith("2026-10-08T10:00:00"));
      Assert.That(record.endTime, Does.StartWith("2026-10-08T10:00:42"));
    }

    [Test]
    public void CsvExport_SessionsAndReps_AreParseable()
    {
      var weird = Record("squat", 4, "w");
      weird.exerciseName = "Squats, \"deep\"";
      var sessions = CsvExport.Sessions(new[] { weird, Record("lunge", 2) });
      var lines = sessions.TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None);
      Assert.That(lines, Has.Length.EqualTo(3));
      Assert.That(lines[0], Does.StartWith("sessionId,exerciseId,exercise,"));
      Assert.That(lines[1], Does.Contain("\"Squats, \"\"deep\"\"\""));

      var reps = CsvExport.Reps(new[] { weird }).TrimEnd().Split(new[] { "\r\n" }, StringSplitOptions.None);
      Assert.That(reps, Has.Length.EqualTo(3));
      Assert.That(reps[1], Does.StartWith("w,squat,1,both,1.50,2.00,80,92.0,171.0,Keep your chest up. | Knees out"));
      Assert.That(reps[2], Does.Contain(",left,"));
      Assert.That(reps[2], Does.Contain(",100,,,"), "NaN range exported as empty cells");
    }

    [Test]
    public void CsvExport_NeutralisesSpreadsheetFormulas()
    {
      Assert.That(CsvExport.Escape("=HYPERLINK(\"x\")"), Does.StartWith("\"'="));
      Assert.That(CsvExport.Escape("-12.5"), Is.EqualTo("-12.5"));
      Assert.That(CsvExport.Escape("plain"), Is.EqualTo("plain"));
    }

    [Test]
    public void Stats_StreakWeekAndPersonalBest()
    {
      var now = new DateTime(2026, 10, 22, 18, 0, 0, DateTimeKind.Local); // a Thursday
      SessionRecord At(string id, int daysAgo, int reps)
      {
        var r = Record("squat", reps, id);
        r.startTime = SessionRecord.ToIso(now.AddDays(-daysAgo).AddHours(-1));
        return r;
      }
      var sessions = new[] { At("a", 5, 6), At("b", 2, 8), At("c", 1, 7), At("d", 0, 9) };
      Assert.That(HistoryStats.StreakDays(sessions, now), Is.EqualTo(3));
      Assert.That(HistoryStats.StreakDays(sessions.Take(3), now), Is.EqualTo(2), "yesterday still counts before today's workout");
      Assert.That(HistoryStats.ThisWeek(sessions, now).Count(), Is.EqualTo(3), "Monday-based week");
      Assert.That(HistoryStats.Best(sessions, "squat").sessionId, Is.EqualTo("d"));
      Assert.That(HistoryStats.Last(sessions, "squat").sessionId, Is.EqualTo("d"));
      Assert.That(HistoryStats.IsPersonalBest(sessions, sessions[3]), Is.True);
      Assert.That(HistoryStats.IsPersonalBest(sessions, sessions[2]), Is.False);
      Assert.That(HistoryStats.IsPersonalBest(sessions, sessions[0]), Is.False, "the first session isn't a 'new' best");
    }
  }
}
