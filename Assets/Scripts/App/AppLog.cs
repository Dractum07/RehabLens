using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   Rolling log file (persistentDataPath/logs/rehablens.log, 512 KB, 2 older files kept) fed from
  ///   Unity's log, so a tester can share it from Settings > About after a problem on the device.
  ///   Thread-safe: MediaPipe callbacks log from worker threads.
  /// </summary>
  public static class AppLog
  {
    private const long MaxBytes = 512 * 1024;
    private const int KeepFiles = 2;
    private static readonly object Gate = new object();
    private static StreamWriter _writer;
    private static string _path;
    private static bool _started;

    public static string FilePath => _path;

    public static void Start()
    {
      if (_started)
      {
        return;
      }
      _started = true;
      try
      {
        var dir = Path.Combine(Application.persistentDataPath, "logs");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "rehablens.log");
        Open();
        Application.logMessageReceivedThreaded += OnLog;
        Write("INFO", $"--- RehabLens {Application.version} on {SystemInfo.deviceModel} (Android API / OS: {SystemInfo.operatingSystem}) ---", null);
      }
      catch (Exception e)
      {
        Debug.LogWarning("[AppLog] Log file disabled: " + e.Message);
      }
    }

    public static void Stop()
    {
      Application.logMessageReceivedThreaded -= OnLog;
      lock (Gate)
      {
        _writer?.Dispose();
        _writer = null;
      }
      _started = false;
    }

    /// <summary>The current log plus the previous file, oldest first (for sharing).</summary>
    public static string ReadAll()
    {
      lock (Gate)
      {
        _writer?.Flush();
        var sb = new StringBuilder();
        for (var k = KeepFiles; k >= 0; k--)
        {
          var p = k == 0 ? _path : $"{_path}.{k}";
          if (p != null && File.Exists(p))
          {
            using var stream = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            sb.Append(reader.ReadToEnd());
          }
        }
        return sb.ToString();
      }
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
      var level = type == LogType.Log ? "INFO" : type == LogType.Warning ? "WARN" : "ERROR";
      Write(level, condition, type == LogType.Exception || type == LogType.Error ? stackTrace : null);
    }

    private static void Write(string level, string message, string stack)
    {
      lock (Gate)
      {
        if (_writer == null)
        {
          return;
        }
        try
        {
          _writer.Write(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
          _writer.Write(' ');
          _writer.Write(level);
          _writer.Write(' ');
          _writer.WriteLine(message);
          if (!string.IsNullOrEmpty(stack))
          {
            _writer.WriteLine(stack.TrimEnd());
          }
          if (_writer.BaseStream.Length > MaxBytes)
          {
            Roll();
          }
        }
        catch (IOException)
        {
          // Storage full or revoked: drop log lines rather than crash the app.
        }
      }
    }

    private static void Open()
    {
      var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
      _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    private static void Roll()
    {
      _writer.Dispose();
      for (var k = KeepFiles; k >= 1; k--)
      {
        var from = k == 1 ? _path : $"{_path}.{k - 1}";
        var to = $"{_path}.{k}";
        if (File.Exists(to))
        {
          File.Delete(to);
        }
        if (File.Exists(from))
        {
          File.Move(from, to);
        }
      }
      Open();
    }
  }
}
