using System;
using System.Collections.Generic;
using System.IO;
using RehabLens.Core;
using RehabLens.Core.Storage;
using RehabLens.UI;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   The app's access to session history: opens the SQLite repository (importing the old JSON
  ///   history once), keeps an in-memory copy for the screens, and reports storage failures as
  ///   <see cref="Error" /> instead of throwing, so the UI can show a designed error state.
  /// </summary>
  public sealed class HistoryService : IDisposable
  {
    private HistoryRepository _repo;
    private List<SessionRecord> _sessions = new List<SessionRecord>();

    /// <summary>Fires after any change (save, delete, clear, restore).</summary>
    public event Action Changed;

    /// <summary>All sessions, oldest first.</summary>
    public IReadOnlyList<SessionRecord> Sessions => _sessions;

    /// <summary>Why history is unavailable (null when it works).</summary>
    public string Error { get; private set; }

    public bool IsAvailable => _repo != null;

    /// <summary>The previous database was unreadable and was set aside (show a one-time notice).</summary>
    public bool RecoveredFromCorruption => _repo != null && _repo.RecoveredFromCorruption;

    public int ImportedLegacySessions { get; private set; }

    public string DatabasePath { get; private set; }

    public void Open(string directory)
    {
      DatabasePath = Path.Combine(directory, HistoryRepository.DefaultFileName);
      try
      {
        _repo = new HistoryRepository(DatabasePath);
        try
        {
          ImportedLegacySessions = LegacyHistoryImport.ImportIfPresent(_repo, Path.Combine(directory, LegacyHistoryImport.LegacyFileName));
        }
        catch (Exception e)
        {
          // The database works; a failed one-time import (e.g. the old file couldn't be renamed)
          // mustn't take history down with it. Sessions already imported are upserted again next time.
          Debug.LogWarning($"[HistoryService] Importing the old JSON history failed: {e}");
        }
        Reload();
        Debug.Log($"[HistoryService] SQLite {SqliteConnection.LibraryVersion}, schema {_repo.SchemaVersion}, {_sessions.Count} sessions in {DatabasePath}");
      }
      catch (Exception e)
      {
        // The native SQLite library failed on this device, or storage is unavailable. No silent
        // fallback to another format: history is reported unavailable and the app keeps working.
        Debug.LogError($"[HistoryService] Session history unavailable: {e}");
        Error = e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException
          ? Strings.T("storage.native")
          : Strings.F("storage.failed", e.Message);
        _repo?.Dispose();
        _repo = null;
      }
    }

    public void Reload()
    {
      if (_repo == null)
      {
        return;
      }
      _sessions = _repo.LoadAll();
      Changed?.Invoke();
    }

    public bool Save(SessionRecord record)
    {
      if (!Try(() => _repo.Upsert(record)))
      {
        return false;
      }
      var index = _sessions.FindIndex(s => s.sessionId == record.sessionId);
      if (index >= 0)
      {
        _sessions[index] = record;
      }
      else
      {
        _sessions.Add(record);
        _sessions.Sort((a, b) => string.CompareOrdinal(a.startTime, b.startTime));
      }
      Changed?.Invoke();
      return true;
    }

    /// <summary>Deletes a session; returns it (for Undo) or null.</summary>
    public SessionRecord Delete(string sessionId)
    {
      var record = _sessions.Find(s => s.sessionId == sessionId);
      if (record == null || !Try(() => _repo.Delete(sessionId)))
      {
        return null;
      }
      _sessions.Remove(record);
      Changed?.Invoke();
      return record;
    }

    public bool Restore(SessionRecord record) => record != null && Save(record);

    public bool Clear()
    {
      if (!Try(() => _repo.Clear()))
      {
        return false;
      }
      _sessions.Clear();
      Changed?.Invoke();
      return true;
    }

    /// <summary>Writes sessions.csv and reps.csv and opens the share sheet. Returns a user-facing result line.</summary>
    public string ExportCsv(IReadOnlyCollection<SessionRecord> sessions)
    {
      if (sessions.Count == 0)
      {
        return Strings.T("history.export.empty");
      }
      try
      {
        var result = AndroidShare.ShareFiles(Strings.T("history.export.subject"),
          (CsvExport.SessionsFileName, CsvExport.Sessions(sessions)),
          (CsvExport.RepsFileName, CsvExport.Reps(sessions)));
        return result.Shared ? Strings.F("history.export.shared", sessions.Count) : Strings.F("history.export.saved", result.Location);
      }
      catch (Exception e)
      {
        Debug.LogException(e);
        return Strings.F("history.export.failed", e.Message);
      }
    }

    private bool Try(Action action)
    {
      if (_repo == null)
      {
        return false;
      }
      try
      {
        action();
        return true;
      }
      catch (Exception e) when (e is SqliteException || e is IOException || e is ArgumentException)
      {
        Debug.LogException(e);
        return false;
      }
    }

    public void Dispose()
    {
      _repo?.Dispose();
      _repo = null;
    }
  }
}
