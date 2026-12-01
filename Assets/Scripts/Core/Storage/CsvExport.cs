using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RehabLens.Core.Storage
{
  /// <summary>
  ///   The only export format: two RFC 4180 CSV files that open in any spreadsheet.
  ///   sessions.csv has one row per session; reps.csv has one row per rep, joined on sessionId.
  /// </summary>
  public static class CsvExport
  {
    public const string SessionsFileName = "sessions.csv";
    public const string RepsFileName = "reps.csv";

    public static string Sessions(IEnumerable<SessionRecord> sessions)
    {
      var sb = new StringBuilder();
      sb.Append("sessionId,exerciseId,exercise,mode,startTime,endTime,status,targetReps,targetSeconds,completedReps,goodReps,partialReps,")
        .Append("heldSeconds,timeInPositionSeconds,formPercent,durationSec,avgRepSec,camera,appVersion,topFault\r\n");
      foreach (var r in sessions)
      {
        var topFault = r.faultCounts != null && r.faultCounts.Length > 0 ? r.faultCounts[0].message : "";
        Row(sb, r.sessionId, r.exerciseId, r.exerciseName, r.mode, r.startTime, r.endTime, r.status, Num(r.targetReps), Num(r.targetSeconds, "0.#"),
          Num(r.completedReps), Num(r.goodReps), Num(r.partialReps), Num(r.heldSeconds, "0.0"), Num(r.timeInPositionSeconds, "0.0"),
          Num(r.formPercent, "0.0"), Num(r.durationSec, "0.0"), Num(r.AverageRepSeconds, "0.00"), r.camera, r.appVersion, topFault);
      }
      return sb.ToString();
    }

    public static string Reps(IEnumerable<SessionRecord> sessions)
    {
      var sb = new StringBuilder();
      sb.Append("sessionId,exerciseId,rep,side,startSec,durationSec,formScore,minValue,maxValue,faults\r\n");
      foreach (var r in sessions)
      {
        foreach (var e in r.reps ?? System.Array.Empty<SessionRepEntry>())
        {
          var side = e.side == 0 ? "left" : e.side == 1 ? "right" : "both";
          Row(sb, r.sessionId, r.exerciseId, Num(e.index), side, Num(e.time, "0.00"), Num(e.duration, "0.00"), Num(e.formScore, "0"),
            Num(e.minAngle, "0.0"), Num(e.maxAngle, "0.0"), string.Join(" | ", e.faults ?? System.Array.Empty<string>()));
        }
      }
      return sb.ToString();
    }

    private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Num(float value, string format) => float.IsNaN(value) ? "" : value.ToString(format, CultureInfo.InvariantCulture);

    private static void Row(StringBuilder sb, params string[] cells)
    {
      for (var i = 0; i < cells.Length; i++)
      {
        if (i > 0)
        {
          sb.Append(',');
        }
        sb.Append(Escape(cells[i]));
      }
      sb.Append("\r\n");
    }

    /// <summary>Quotes a cell that holds a comma, quote or line break; a leading = + - @ is prefixed with ' so spreadsheets don't run it as a formula.</summary>
    public static string Escape(string value)
    {
      value ??= "";
      if (value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0 && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
      {
        value = "'" + value;
      }
      return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
  }
}
