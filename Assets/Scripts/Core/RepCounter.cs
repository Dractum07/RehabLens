using UnityEngine;

namespace RehabLens.Core
{
  public enum RepPhase { Unknown, Rest, Moving, Peak }

  public enum RepEvent
  {
    None,
    /// <summary>Left the rest zone.</summary>
    Started,
    ReachedPeak,
    /// <summary>Came back to rest after reaching the peak: one rep.</summary>
    Completed,
    /// <summary>Came back to rest having gone part of the way but never reaching the peak.</summary>
    Partial,
    /// <summary>
    ///   Reached the peak value but the peak conditions (e.g. "wrists above head") never held, then
    ///   came back to rest: not a rep. Reported separately so the caller can name the missing condition.
    /// </summary>
    Gated,
    /// <summary>A full rest → peak → rest cycle faster than minRepSeconds; ignored as tracking jitter.</summary>
    TooFast,
  }

  /// <summary>
  ///   Counts reps from one metric stream: rest zone → peak zone → rest zone is one rep. Works in
  ///   either direction (knee angle falls during a squat; shoulder angle rises during a jumping
  ///   jack). The gap between the two thresholds is the hysteresis band, so noise near one
  ///   threshold can't produce extra reps. A rep also needs:
  ///   - the full range: the peak must be reached with its extra conditions (peakConditionsMet),
  ///   - a real return to the start position (restConditionsMet, e.g. feet back together),
  ///   - at least minRepSeconds from leaving rest to returning (rejects jitter).
  ///   Counting only starts once the user is first seen in the rest position.
  /// </summary>
  public sealed class RepCounter
  {
    private readonly float _rest;
    private readonly float _peak;
    private readonly float _minRepSeconds;
    private readonly float _partialFraction;

    private double _leftRestAt;
    private double _excludedSeconds;
    private float _bestProgress;
    private bool _gated;

    public RepPhase Phase { get; private set; } = RepPhase.Unknown;
    public int Count { get; private set; }

    /// <summary>0 = at/behind the rest threshold, 1 = at/past the peak threshold.</summary>
    public float Progress { get; private set; }

    /// <summary>When the current movement left the rest zone.</summary>
    public double MovementStartedAt => _leftRestAt;

    /// <summary>How long the current movement has really taken at <paramref name="time" />: excluded gaps don't count.</summary>
    public double MovementSeconds(double time) => time - _leftRestAt - _excludedSeconds;

    /// <summary>Time nobody was being tracked (pose lost, set paused): not part of the current movement.</summary>
    public void ExcludeTime(double seconds) => _excludedSeconds += seconds;

    public RepCounter(float restThreshold, float peakThreshold, float minRepSeconds, float partialFraction)
    {
      _rest = restThreshold;
      _peak = peakThreshold;
      _minRepSeconds = minRepSeconds;
      _partialFraction = partialFraction;
    }

    /// <param name="peakConditionsMet">All peak conditions hold (needed for the peak to count).</param>
    /// <param name="restConditionsMet">All start-position conditions hold (needed to be back at rest).</param>
    /// <param name="engaged">
    ///   The movement is actually being attempted (e.g. hands above the shoulders for a press).
    ///   While not engaged, progress doesn't count towards a partial or a gated miss, so lowering
    ///   your arms to your sides isn't reported as a failed press.
    /// </param>
    public RepEvent Update(float value, double time, bool peakConditionsMet = true, bool restConditionsMet = true, bool engaged = true)
    {
      Progress = Mathf.Clamp01((value - _rest) / (_peak - _rest));
      var countedProgress = engaged ? Progress : 0f;
      var inRestZone = Progress <= 0f;
      var inPeakZone = Progress >= 1f;
      var atRest = inRestZone && restConditionsMet;
      var atPeak = inPeakZone && peakConditionsMet;

      switch (Phase)
      {
        case RepPhase.Unknown:
          if (atRest)
          {
            Phase = RepPhase.Rest;
          }
          return RepEvent.None;

        case RepPhase.Rest:
          if (inRestZone)
          {
            return RepEvent.None;
          }
          _leftRestAt = time;
          _excludedSeconds = 0.0;
          _bestProgress = countedProgress;
          _gated = engaged && inPeakZone && !peakConditionsMet;
          Phase = atPeak ? RepPhase.Peak : RepPhase.Moving;
          return RepEvent.Started;

        case RepPhase.Moving:
          _bestProgress = Mathf.Max(_bestProgress, countedProgress);
          _gated |= engaged && inPeakZone && !peakConditionsMet;
          if (atPeak)
          {
            Phase = RepPhase.Peak;
            return RepEvent.ReachedPeak;
          }
          if (atRest)
          {
            Phase = RepPhase.Rest;
            if (_gated)
            {
              return RepEvent.Gated;
            }
            return _bestProgress >= _partialFraction ? RepEvent.Partial : RepEvent.None;
          }
          return RepEvent.None;

        case RepPhase.Peak:
          if (!atRest)
          {
            return RepEvent.None;
          }
          Phase = RepPhase.Rest;
          if (MovementSeconds(time) < _minRepSeconds)
          {
            return RepEvent.TooFast;
          }
          Count++;
          return RepEvent.Completed;
      }
      return RepEvent.None;
    }
  }
}
