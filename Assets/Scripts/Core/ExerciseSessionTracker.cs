using System;
using System.Collections.Generic;
using UnityEngine;

namespace RehabLens.Core
{
  public enum TrackerEventKind
  {
    RepCompleted,
    /// <summary>A movement that wasn't a full rep: too shallow (partial cue) or missing a peak condition (that check's cue).</summary>
    PartialRep,
    FaultStarted,
    /// <summary>An active fault has been corrected (back in range for a moment).</summary>
    FaultCleared,
    TargetReached,
  }

  public readonly struct TrackerEvent
  {
    public readonly TrackerEventKind Kind;
    /// <summary>The cue for faults/partial reps; empty otherwise.</summary>
    public readonly string Message;
    /// <summary>For RepCompleted: whether the rep had no major fault.</summary>
    public readonly bool GoodRep;
    public readonly int RepCount;

    public TrackerEvent(TrackerEventKind kind, string message, bool goodRep, int repCount)
    {
      Kind = kind;
      Message = message ?? "";
      GoodRep = goodRep;
      RepCount = repCount;
    }
  }

  /// <summary>One counted rep, for the session record and the per-rep chart.</summary>
  public sealed class RepRecord
  {
    /// <summary>1-based.</summary>
    public int Index;
    /// <summary>-1 = both/combined, 0 = left, 1 = right (alternating exercises).</summary>
    public int Side;
    /// <summary>Seconds since the session's first frame when the movement started.</summary>
    public float StartTime;
    public float Duration;
    /// <summary>0-100: share of the rep's frames with no fault active.</summary>
    public float FormScore;
    /// <summary>Cues of the major faults during this rep (empty = a clean rep).</summary>
    public string[] Faults;
    public float MinValue;
    public float MaxValue;
  }

  /// <summary>
  ///   Runs one exercise session over a stream of <see cref="PoseFrame" />s: smooths the primary
  ///   metric, counts reps (or times a hold), checks position and form rules, records each rep, and
  ///   keeps the tallies the summary and history need. Pure C#, driven identically by the app and
  ///   the EditMode tests, and allocation-free per frame (only completed reps allocate).
  ///
  ///   Definitions used everywhere (summary, history, charts):
  ///   - A <b>major fault</b> is a form rule that stayed out of range for its minDurationSeconds
  ///     (≈0.4 s), so brief tracking flicker never counts.
  ///   - <b>Form %</b> (reps) = clean reps / counted reps × 100, where a clean rep had no major fault
  ///     at any point since the previous rep. Partial / gated movements are not reps and don't count.
  ///   - <b>Form %</b> (hold) = seconds held in good form / seconds in position × 100.
  ///   - <b>Per-rep form score</b> = share of the rep's frames with no fault active × 100.
  ///   - The <b>hold timer</b> (HoldSeconds) only runs while in position with no fault active, so
  ///     a sagging plank pauses it.
  /// </summary>
  public sealed class ExerciseSessionTracker
  {
    private const float SmoothingAlpha = 0.5f;
    private const double SmoothingResetGapSeconds = 0.5;
    private const double PositionEnterSeconds = 0.3;
    private const double PositionExitSeconds = 0.6;
    private const double MaxFrameGapSeconds = 0.5;
    private const double FaultClearSeconds = 0.3;

    private sealed class Smoother
    {
      private float _value = float.NaN;
      private double _time;

      public float Next(float x, double time)
      {
        if (float.IsNaN(_value) || time - _time > SmoothingResetGapSeconds)
        {
          _value = x;
        }
        else
        {
          _value += SmoothingAlpha * (x - _value);
        }
        _time = time;
        return _value;
      }
    }

    private sealed class RuleState
    {
      public readonly FormRuleDefinition Rule;
      public double ViolatingSince = -1;
      public double InRangeSince = -1;
      public bool Active;

      public RuleState(FormRuleDefinition rule) => Rule = rule;
    }

    /// <summary>What happened since the previous rep of one counter.</summary>
    private sealed class RepAccumulator
    {
      public readonly HashSet<string> Faults = new HashSet<string>();
      public int Frames;
      public int FaultFrames;
      public float Min = float.PositiveInfinity;
      public float Max = float.NegativeInfinity;
      /// <summary>The cue of the peak condition that was missing at the top of this movement.</summary>
      public string GateCue = "";

      public void Reset()
      {
        GateCue = "";
        Faults.Clear();
        Frames = 0;
        FaultFrames = 0;
        Min = float.PositiveInfinity;
        Max = float.NegativeInfinity;
      }
    }

    private readonly RepCounter[] _counters;
    private readonly Smoother[] _counterSmoothers;
    private readonly RepAccumulator[] _accumulators;
    private readonly Smoother _displaySmoother = new Smoother();
    private readonly RuleState[] _rules;
    private readonly Dictionary<string, int> _faultCounts = new Dictionary<string, int>();
    private readonly HashSet<PoseLandmark> _activeFaultJoints = new HashSet<PoseLandmark>();
    private readonly List<RepRecord> _repRecords = new List<RepRecord>();

    private bool _hasLastTimestamp;
    private bool _hasSeenPose;
    private double _lastTimestamp;
    private bool _hasStartTime;
    private double _startTime;
    private double _positionPendingSince = -1;
    private bool _targetReachedRaised;

    public ExerciseDefinition Exercise { get; }

    public event Action<TrackerEvent> EventRaised;

    public int Reps { get; private set; }
    public int GoodReps { get; private set; }
    public int PartialReps { get; private set; }

    /// <summary>The hold timer: seconds in position with no fault active (what the target counts).</summary>
    public float HoldSeconds { get; private set; }
    /// <summary>All seconds in position, faults or not.</summary>
    public float TimeInPositionSeconds { get; private set; }

    /// <summary>All position checks have passed (debounced). Always true when there are none.</summary>
    public bool InPosition { get; private set; }

    /// <summary>Smoothed primary metric for display; NaN when it couldn't be measured last frame.</summary>
    public float PrimaryValue { get; private set; } = float.NaN;

    public bool IsComplete { get; private set; }

    public IReadOnlyList<RepRecord> RepRecords => _repRecords;

    /// <summary>Cue of the first currently-active fault, or null when form is good.</summary>
    public string ActiveCue
    {
      get
      {
        for (var i = 0; i < _rules.Length; i++)
        {
          if (_rules[i].Active)
          {
            return _rules[i].Rule.Cue;
          }
        }
        return null;
      }
    }

    public IReadOnlyCollection<PoseLandmark> ActiveFaultJoints => _activeFaultJoints;

    /// <summary>How often each cue fired (major faults and partial/gated reps), keyed by cue text.</summary>
    public IReadOnlyDictionary<string, int> FaultCounts => _faultCounts;

    /// <summary>Form % as defined in the class summary; 0 before anything is recorded.</summary>
    public float AccuracyPercent
    {
      get
      {
        if (Exercise.Mode == ExerciseMode.Hold)
        {
          return TimeInPositionSeconds > 0f ? 100f * HoldSeconds / TimeInPositionSeconds : 0f;
        }
        return Reps > 0 ? 100f * GoodReps / Reps : 0f;
      }
    }

    public RepPhase Phase
    {
      get
      {
        var phase = RepPhase.Unknown;
        for (var i = 0; i < _counters.Length; i++)
        {
          var p = _counters[i].Phase;
          if (p == RepPhase.Peak)
          {
            return RepPhase.Peak;
          }
          if (p == RepPhase.Moving)
          {
            phase = RepPhase.Moving;
          }
          else if (p == RepPhase.Rest && phase == RepPhase.Unknown)
          {
            phase = RepPhase.Rest;
          }
        }
        return phase;
      }
    }

    /// <summary>Per-counter phase (index 0 = combined or left, 1 = right), for the debug view.</summary>
    public RepPhase CounterPhase(int index) => index >= 0 && index < _counters.Length ? _counters[index].Phase : RepPhase.Unknown;

    public int CounterCount => _counters.Length;

    public ExerciseSessionTracker(ExerciseDefinition exercise)
    {
      Exercise = exercise ?? throw new ArgumentNullException(nameof(exercise));
      var counterCount = exercise.Mode == ExerciseMode.Reps ? (exercise.PerSide ? 2 : 1) : 0;
      _counters = new RepCounter[counterCount];
      _counterSmoothers = new Smoother[counterCount];
      _accumulators = new RepAccumulator[counterCount];
      for (var i = 0; i < counterCount; i++)
      {
        _counters[i] = new RepCounter(exercise.RestThreshold, exercise.PeakThreshold, exercise.MinRepSeconds, exercise.PartialFraction);
        _counterSmoothers[i] = new Smoother();
        _accumulators[i] = new RepAccumulator();
      }
      _rules = new RuleState[exercise.FormRules.Count];
      for (var i = 0; i < _rules.Length; i++)
      {
        _rules[i] = new RuleState(exercise.FormRules[i]);
      }
      InPosition = exercise.PositionChecks.Count == 0;
    }

    public void Update(PoseFrame frame)
    {
      if (IsComplete)
      {
        return;
      }
      if (!frame.HasPose)
      {
        // Counting pauses while the person is out of view, and the gap isn't bridged into hold time.
        _hasLastTimestamp = false;
        PrimaryValue = float.NaN;
        return;
      }

      var t = frame.Timestamp;
      if (!_hasStartTime)
      {
        _hasStartTime = true;
        _startTime = t;
      }
      var dt = _hasLastTimestamp ? Math.Max(0.0, Math.Min(t - _lastTimestamp, MaxFrameGapSeconds)) : 0.0;
      // _lastTimestamp is still the previous frame with a pose, even if no-pose frames came since.
      if (t - _lastTimestamp > MaxFrameGapSeconds && _hasSeenPose)
      {
        SkipGap(t - _lastTimestamp);
      }
      _hasSeenPose = true;
      _hasLastTimestamp = true;
      _lastTimestamp = t;

      PrimaryValue = MetricEvaluator.TryEvaluate(Exercise.Primary, frame, out var display) ? _displaySmoother.Next(display, t) : float.NaN;

      UpdatePosition(frame, t);
      if (!InPosition)
      {
        ClearRules();
        return;
      }

      // Rules first, against the phase as it was coming into this frame, so a fault seen on the
      // frame a rep completes still counts against that rep.
      var anyFault = UpdateRules(frame, t);

      if (Exercise.Mode == ExerciseMode.Reps)
      {
        UpdateReps(frame, t, anyFault);
      }
      else
      {
        TimeInPositionSeconds += (float)dt;
        if (!anyFault)
        {
          HoldSeconds += (float)dt;
        }
        if (Exercise.TargetHoldSeconds > 0f && HoldSeconds >= Exercise.TargetHoldSeconds)
        {
          RaiseTargetReached();
        }
      }
    }

    /// <summary>
    ///   Nothing was tracked for <paramref name="seconds" />. Half-finished debounce timers restart
    ///   (the gap isn't time spent in, or out of, position or good form) and the gap is left out of
    ///   the current movement. Faults that were already active stay active until seen corrected.
    /// </summary>
    private void SkipGap(double seconds)
    {
      _positionPendingSince = -1;
      for (var i = 0; i < _rules.Length; i++)
      {
        _rules[i].ViolatingSince = -1;
        _rules[i].InRangeSince = -1;
      }
      for (var i = 0; i < _counters.Length; i++)
      {
        _counters[i].ExcludeTime(seconds);
      }
    }

    private void UpdatePosition(PoseFrame frame, double t)
    {
      if (Exercise.PositionChecks.Count == 0)
      {
        return;
      }

      var raw = AllPass(Exercise.PositionChecks, frame, out _);
      if (raw == InPosition)
      {
        _positionPendingSince = -1;
        return;
      }
      if (_positionPendingSince < 0)
      {
        _positionPendingSince = t;
      }
      if (t - _positionPendingSince >= (raw ? PositionEnterSeconds : PositionExitSeconds))
      {
        InPosition = raw;
        _positionPendingSince = -1;
      }
    }

    private static bool AllPass(IReadOnlyList<RangeRequirement> checks, PoseFrame frame, out RangeRequirement firstFailed)
    {
      for (var i = 0; i < checks.Count; i++)
      {
        var check = checks[i];
        if (!MetricEvaluator.TryEvaluate(check.Metric, frame, out var v) || !check.Contains(v))
        {
          firstFailed = check;
          return false;
        }
      }
      firstFailed = null;
      return true;
    }

    /// <returns>Whether any fault is active after this frame.</returns>
    private bool UpdateRules(PoseFrame frame, double t)
    {
      var phase = Phase;
      var anyActive = false;
      _activeFaultJoints.Clear();
      for (var r = 0; r < _rules.Length; r++)
      {
        var state = _rules[r];
        var rule = state.Rule;
        if (!Applies(rule.Phase, phase))
        {
          Deactivate(state, raiseCleared: false);
          continue;
        }

        // An unmeasurable frame (e.g. a joint briefly low-visibility) leaves the rule as it was,
        // rather than clearing an active fault or restarting the violation timer.
        if (MetricEvaluator.TryEvaluate(rule.Range.Metric, frame, out var value))
        {
          if (rule.Range.Contains(value))
          {
            state.ViolatingSince = -1;
            if (state.Active)
            {
              // Clear only after the metric has stayed back in range for a moment, so a value
              // jittering around the limit isn't flagged (and spoken) again and again.
              if (state.InRangeSince < 0)
              {
                state.InRangeSince = t;
              }
              if (t - state.InRangeSince >= FaultClearSeconds)
              {
                Deactivate(state, raiseCleared: true);
              }
            }
          }
          else
          {
            state.InRangeSince = -1;
            if (state.ViolatingSince < 0)
            {
              state.ViolatingSince = t;
            }
            if (!state.Active && t - state.ViolatingSince >= rule.MinDurationSeconds)
            {
              state.Active = true;
              RecordFault(rule.Cue);
              EventRaised?.Invoke(new TrackerEvent(TrackerEventKind.FaultStarted, rule.Cue, false, Reps));
            }
          }
        }

        if (state.Active)
        {
          anyActive = true;
          foreach (var joint in rule.Highlight)
          {
            _activeFaultJoints.Add(joint);
          }
          // Recorded every frame, not just on activation: a fault that persists across several
          // reps makes each of them a bad rep, not only the one where it started.
          for (var i = 0; i < _accumulators.Length; i++)
          {
            _accumulators[i].Faults.Add(rule.Cue);
          }
        }
      }
      return anyActive;
    }

    private void Deactivate(RuleState state, bool raiseCleared)
    {
      var wasActive = state.Active;
      state.Active = false;
      state.ViolatingSince = -1;
      state.InRangeSince = -1;
      if (wasActive && raiseCleared)
      {
        EventRaised?.Invoke(new TrackerEvent(TrackerEventKind.FaultCleared, state.Rule.Cue, true, Reps));
      }
    }

    private static bool Applies(RulePhase rulePhase, RepPhase current)
    {
      switch (rulePhase)
      {
        case RulePhase.Any:
          return true;
        case RulePhase.Rest:
          return current == RepPhase.Rest || current == RepPhase.Unknown;
        case RulePhase.Moving:
          return current == RepPhase.Moving || current == RepPhase.Peak;
        case RulePhase.Peak:
          return current == RepPhase.Peak;
        default:
          return false;
      }
    }

    private void ClearRules()
    {
      for (var i = 0; i < _rules.Length; i++)
      {
        Deactivate(_rules[i], raiseCleared: false);
      }
      _activeFaultJoints.Clear();
    }

    private void UpdateReps(PoseFrame frame, double t, bool anyFault)
    {
      // Gate conditions are whole-body checks shared by both legs' counters.
      EvaluatePeakChecks(frame, out var peakOk, out var engaged, out var failedPeak);
      var restOk = AllPass(Exercise.RestChecks, frame, out _);

      if (Exercise.PerSide)
      {
        for (var side = 0; side < 2; side++)
        {
          if (MetricEvaluator.TryEvaluateSide(Exercise.Primary, frame, side == 1, out var v, out _))
          {
            StepCounter(side, _counterSmoothers[side].Next(v, t), t, peakOk, restOk, engaged, failedPeak, anyFault);
          }
        }
      }
      else if (MetricEvaluator.TryEvaluate(Exercise.Primary, frame, out var value))
      {
        StepCounter(0, _counterSmoothers[0].Next(value, t), t, peakOk, restOk, engaged, failedPeak, anyFault);
      }
    }

    /// <summary>
    ///   Peak checks with a cue are required at the top (missing one = a gated miss, reported with
    ///   that cue). Peak checks without a cue say whether the movement is engaged at all; see
    ///   RepCounter.Update. failedCued is the first cue-bearing check that failed, if any.
    /// </summary>
    private void EvaluatePeakChecks(PoseFrame frame, out bool allPass, out bool engaged, out RangeRequirement failedCued)
    {
      allPass = true;
      engaged = true;
      failedCued = null;
      var checks = Exercise.PeakChecks;
      for (var i = 0; i < checks.Count; i++)
      {
        var check = checks[i];
        if (MetricEvaluator.TryEvaluate(check.Metric, frame, out var v) && check.Contains(v))
        {
          continue;
        }
        allPass = false;
        if (string.IsNullOrEmpty(check.Cue))
        {
          engaged = false;
        }
        else if (failedCued == null)
        {
          failedCued = check;
        }
      }
    }

    private void StepCounter(int index, float value, double t, bool peakOk, bool restOk, bool engaged, RangeRequirement failedPeak, bool anyFault)
    {
      var counter = _counters[index];
      var acc = _accumulators[index];
      if (counter.Phase == RepPhase.Moving || counter.Phase == RepPhase.Peak || counter.Progress > 0f)
      {
        acc.Min = Mathf.Min(acc.Min, value);
        acc.Max = Mathf.Max(acc.Max, value);
      }
      acc.Frames++;
      if (anyFault)
      {
        acc.FaultFrames++;
      }
      var repEvent = counter.Update(value, t, peakOk, restOk, engaged);
      if (repEvent == RepEvent.Started)
      {
        acc.GateCue = "";
      }
      if (engaged && !peakOk && counter.Progress >= 1f && failedPeak != null)
      {
        // Remember which condition was missing at the top of the movement, for the miss cue. Read
        // after Update, so Progress is this frame's: a peak can last a single frame.
        acc.GateCue = failedPeak.Cue;
      }
      switch (repEvent)
      {
        case RepEvent.Started:
          acc.Min = Mathf.Min(acc.Min, value);
          acc.Max = Mathf.Max(acc.Max, value);
          break;
        case RepEvent.Completed:
          CompleteRep(index, counter, acc, t);
          break;
        case RepEvent.Partial:
        case RepEvent.Gated:
          var cue = repEvent == RepEvent.Gated && !string.IsNullOrEmpty(acc.GateCue) ? acc.GateCue : Exercise.PartialCue;
          PartialReps++;
          if (!string.IsNullOrEmpty(cue))
          {
            RecordFault(cue);
          }
          // A movement that wasn't a rep doesn't carry its faults over to the next one.
          acc.Reset();
          EventRaised?.Invoke(new TrackerEvent(TrackerEventKind.PartialRep, cue, false, Reps));
          break;
      }
    }

    private void CompleteRep(int index, RepCounter counter, RepAccumulator acc, double t)
    {
      var good = acc.Faults.Count == 0;
      Reps++;
      if (good)
      {
        GoodReps++;
      }
      var faults = new string[acc.Faults.Count];
      acc.Faults.CopyTo(faults);
      _repRecords.Add(new RepRecord
      {
        Index = Reps,
        Side = Exercise.PerSide ? index : -1,
        StartTime = (float)(counter.MovementStartedAt - _startTime),
        Duration = (float)counter.MovementSeconds(t),
        FormScore = acc.Frames > 0 ? 100f * (acc.Frames - acc.FaultFrames) / acc.Frames : 100f,
        Faults = faults,
        MinValue = float.IsPositiveInfinity(acc.Min) ? float.NaN : acc.Min,
        MaxValue = float.IsNegativeInfinity(acc.Max) ? float.NaN : acc.Max,
      });
      acc.Reset();
      EventRaised?.Invoke(new TrackerEvent(TrackerEventKind.RepCompleted, "", good, Reps));
      if (Exercise.TargetReps > 0 && Reps >= Exercise.TargetReps)
      {
        RaiseTargetReached();
      }
    }

    private void RecordFault(string cue)
    {
      _faultCounts.TryGetValue(cue, out var count);
      _faultCounts[cue] = count + 1;
    }

    private void RaiseTargetReached()
    {
      IsComplete = true;
      if (_targetReachedRaised)
      {
        return;
      }
      _targetReachedRaised = true;
      EventRaised?.Invoke(new TrackerEvent(TrackerEventKind.TargetReached, "", true, Reps));
    }
  }
}
