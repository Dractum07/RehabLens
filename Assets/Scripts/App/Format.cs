using System;
using System.Globalization;
using RehabLens.Core;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>User-facing formatting of results, goals, durations and dates (strings from <see cref="Strings" />).</summary>
  public static class Format
  {
    public static string Duration(float seconds)
    {
      var t = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));
      return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture) : t.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }

    public static string Goal(ExerciseDefinition e) => e.Mode == ExerciseMode.Hold
      ? Strings.F("goal.hold", Mathf.RoundToInt(e.TargetHoldSeconds))
      : Strings.F("goal.reps", e.TargetReps);

    public static string View(ExerciseDefinition e) => e.View == CameraView.Side ? Strings.T("view.side")
      : e.View == CameraView.Front ? Strings.T("view.front") : Strings.T("view.any");

    public static string Framing(ExerciseDefinition e) => e.Framing == FramingMode.UpperBody ? Strings.T("framing.upper")
      : e.Framing == FramingMode.Lying ? Strings.T("framing.lying") : Strings.T("framing.full");

    /// <summary>"8/10 reps", "25/30s held".</summary>
    public static string Result(SessionRecord r)
    {
      if (r.IsHold)
      {
        var held = Mathf.FloorToInt(r.heldSeconds);
        return r.targetSeconds > 0f ? Strings.F("result.hold", held, Mathf.RoundToInt(r.targetSeconds)) : Strings.F("result.holdNoTarget", held);
      }
      return r.targetReps > 0 ? Strings.F("result.reps", r.completedReps, r.targetReps) : Strings.F("result.repsNoTarget", r.completedReps);
    }

    /// <summary>Score without the target: "10 reps", "30s held".</summary>
    public static string Score(SessionRecord r) =>
      r.IsHold ? Strings.F("result.holdNoTarget", Mathf.FloorToInt(r.heldSeconds)) : Strings.F("result.repsNoTarget", r.completedReps);

    public static string RelativeDay(DateTime local, DateTime now)
    {
      var days = (now.Date - local.Date).Days;
      return days <= 0 ? Strings.T("time.today") : days == 1 ? Strings.T("time.yesterday") : Strings.F("time.daysAgo", days);
    }

    public static string When(DateTime local) => local.ToString("ddd d MMM, HH:mm", CultureInfo.CurrentCulture);

    public static string ShortDate(DateTime local) => local.ToString("d MMM", CultureInfo.CurrentCulture);

    public static string Time(DateTime local) => local.ToString("HH:mm", CultureInfo.CurrentCulture);

    public static string Percent(float value) => Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture) + "%";

    public static string Greeting(DateTime now) => now.Hour < 12 ? Strings.T("home.greeting.morning")
      : now.Hour < 18 ? Strings.T("home.greeting.afternoon") : Strings.T("home.greeting.evening");
  }
}
