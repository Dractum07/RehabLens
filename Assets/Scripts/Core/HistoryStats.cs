using System;
using System.Collections.Generic;
using System.Linq;

namespace RehabLens.Core
{
  /// <summary>Derived numbers for the Home header, exercise cards and Summary (personal bests, streaks).</summary>
  public static class HistoryStats
  {
    /// <summary>Monday 00:00 local of the week containing <paramref name="localNow" />.</summary>
    public static DateTime WeekStart(DateTime localNow)
    {
      var offset = ((int)localNow.DayOfWeek + 6) % 7;
      return localNow.Date.AddDays(-offset);
    }

    public static IEnumerable<SessionRecord> ThisWeek(IEnumerable<SessionRecord> sessions, DateTime localNow)
    {
      var start = WeekStart(localNow);
      return sessions.Where(s => s.StartLocal >= start);
    }

    /// <summary>Consecutive days with at least one session, ending today (or yesterday, so a streak isn't lost before today's workout).</summary>
    public static int StreakDays(IEnumerable<SessionRecord> sessions, DateTime localNow)
    {
      var days = new HashSet<DateTime>(sessions.Select(s => s.StartLocal.Date).Where(d => d != DateTime.MinValue.Date));
      var day = localNow.Date;
      if (!days.Contains(day))
      {
        day = day.AddDays(-1);
      }
      var streak = 0;
      while (days.Contains(day))
      {
        streak++;
        day = day.AddDays(-1);
      }
      return streak;
    }

    /// <summary>The latest session of <paramref name="exerciseId" />, or null.</summary>
    public static SessionRecord Last(IEnumerable<SessionRecord> sessions, string exerciseId) =>
      sessions.Where(s => s.exerciseId == exerciseId).OrderBy(s => s.startTime, StringComparer.Ordinal).LastOrDefault();

    /// <summary>
    ///   The best session of <paramref name="exerciseId" /> by reps (or seconds held), ties broken by
    ///   form %, excluding <paramref name="excludeSessionId" />. Null if none.
    /// </summary>
    public static SessionRecord Best(IEnumerable<SessionRecord> sessions, string exerciseId, string excludeSessionId = null) =>
      sessions.Where(s => s.exerciseId == exerciseId && s.sessionId != excludeSessionId && s.Score > 0f)
        .OrderByDescending(s => s.Score).ThenByDescending(s => s.formPercent).FirstOrDefault();

    /// <summary>True when <paramref name="session" /> beats every earlier session of the same exercise (and isn't the first).</summary>
    public static bool IsPersonalBest(IEnumerable<SessionRecord> sessions, SessionRecord session)
    {
      if (session == null || session.Score <= 0f)
      {
        return false;
      }
      var previous = Best(sessions.Where(s => string.CompareOrdinal(s.startTime, session.startTime) < 0), session.exerciseId, session.sessionId);
      return previous != null && (session.Score > previous.Score || (session.Score == previous.Score && session.formPercent > previous.formPercent + 0.5f));
    }
  }
}
