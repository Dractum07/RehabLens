using System;
using System.Collections.Generic;
using RehabLens.Core;
using RehabLens.UI;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   The exercise screen and its flow: camera permission → camera start-up (with designed
  ///   loading / unsupported / failure states) → getting ready (lighting + framing checklist) →
  ///   3-2-1 → live session (rep/hold counting, colour-coded skeleton, alerts) ⇄ paused → summary.
  ///   Leaving the screen stops the camera. Backgrounding the app pauses (never ends) a session and
  ///   saves a snapshot; resuming goes through a fresh 3-2-1. Sessions finish on their own when
  ///   the target is reached, so nobody has to touch the phone mid-set.
  ///   The view (layout and rendering) is in SessionScreen.View.cs.
  /// </summary>
  public partial class SessionScreen : ScreenBase
  {
    private enum Phase { Permission, Starting, Problem, GettingReady, Countdown, Active, Paused }

    [SerializeField] private float _framingHoldSeconds = 1.0f;
    [SerializeField] private float _minBrightness = 0.25f;
    [SerializeField] private float _countdownSeconds = 3f;
    [SerializeField] private float _trackingLostSeconds = 1.0f;
    [Tooltip("Pose missing this long during a session: alert and pause counting until the person is back.")]
    [SerializeField] private float _poseLostAlertSeconds = 1.5f;
    [Tooltip("The same fault's alert sound/voice isn't repeated more often than this.")]
    [SerializeField] private float _faultAlertCooldownSeconds = 3.5f;
    [SerializeField] private float _bannerMinSeconds = 2.5f;
    [SerializeField] private float _flashSeconds = 1.5f;

    private readonly PoseFrame _frame = new PoseFrame();
    private readonly PoseSmoother _smoother = new PoseSmoother();
    // What's shown and framed: rides over single dropped detections.
    private readonly PoseHold _poseHold = new PoseHold();
    private long _frameVersion;
    private float _lastPoseTime = float.NegativeInfinity;

    private Phase _phase;
    private float _phaseEnteredAt;
    private ExerciseDefinition _exercise;
    private ExerciseSessionTracker _tracker;

    private float _framingOkSince = -1f;
    private FramingResult? _lastFraming;
    private float _lastBrightnessCheck = float.NegativeInfinity;
    private bool _tooDark;
    private int _lastCountdownNumber;
    private bool _resuming;

    private DateTime _sessionStartUtc;
    private string _sessionId;
    private float _activeSeconds;
    private bool _finishPending;
    private bool _pausedByBackground;

    private readonly Dictionary<string, float> _lastAlertAt = new Dictionary<string, float>();
    private bool _poseLostAlerted;
    private string _bannerMessage;
    private float _bannerUntil;
    private int _lastHoldBeepSecond = -1;
    private string _flashMessage;
    private bool _flashGood;
    private float _flashUntil;

    public override ScreenId Id => ScreenId.Session;

    public override bool Transparent => true;

    /// <summary>A set has started and isn't finished: running, paused, or counting down to resume.</summary>
    private bool SetInProgress => _tracker != null && (_phase == Phase.Active || _phase == Phase.Paused || (_phase == Phase.Countdown && _resuming));

    public override void OnShow()
    {
      _exercise = App.Selected;
      App.Overlay.SetExercise(_exercise);
      App.Glow.Clear();
      DetachTracker();
      ResetPose();
      PrepareView();
      App.Voice.CommandHeard += OnVoiceCommand;
      App.Voice.StartListening();
      BeginCamera();
    }

    public override void OnHide()
    {
      if (SetInProgress)
      {
        // Shouldn't happen (finishing replaces this screen), but never lose a started session.
        App.History.Save(BuildRecord(SessionStatus.StoppedEarly));
      }
      DetachTracker();
      App.Voice.CommandHeard -= OnVoiceCommand;
      App.Voice.StopListening();
      App.Debug.StopRecording();
      App.Debug.Hide();
      App.Pipeline.StopPipeline();
      App.Glow.Clear();
      ResetPose();
    }

    /// <summary>Android back: during a set, pause and ask before ending; otherwise leave.</summary>
    public override bool HandleBack()
    {
      if (App.Dialog.IsOpen)
      {
        App.Dialog.Cancel();
        return true;
      }
      if (SetInProgress)
      {
        if (_phase != Phase.Paused)
        {
          Pause(false);
        }
        ConfirmEnd();
        return true;
      }
      return false;
    }

    // Camera start-up -------------------------------------------------------------------------

    private void BeginCamera()
    {
      if (!PermissionService.Has(PermissionService.Camera))
      {
        Enter(Phase.Permission);
        return;
      }
      App.Pipeline.StartPipeline(UserSettings.Camera);
      Enter(Phase.Starting);
    }

    private void RequestCamera()
    {
      PermissionService.Request(PermissionService.Camera, state =>
      {
        // The answer can arrive after the user left this screen, or after OnApplicationFocus
        // already started the camera: only act if we're still waiting on it.
        if (!isActiveAndEnabled || _phase != Phase.Permission)
        {
          return;
        }
        if (state == PermissionState.Granted)
        {
          BeginCamera();
        }
        else
        {
          RenderPermission(state);
        }
      });
    }

    private void SwitchCamera()
    {
      UserSettings.Camera = UserSettings.Camera == CameraFacing.Rear ? CameraFacing.Front : CameraFacing.Rear;
      ResetPose();
      BeginCamera();
    }

    private void OnApplicationFocus(bool focused)
    {
      // Back from the system settings page with the permission now allowed.
      if (focused && isActiveAndEnabled && _phase == Phase.Permission && PermissionService.Has(PermissionService.Camera))
      {
        BeginCamera();
      }
    }

    // State machine ---------------------------------------------------------------------------

    private void Enter(Phase phase)
    {
      _phase = phase;
      _phaseEnteredAt = Time.unscaledTime;
      switch (phase)
      {
        case Phase.GettingReady:
          _framingOkSince = -1f;
          _lastFraming = null;
          break;
        case Phase.Countdown:
          _lastCountdownNumber = 0;
          break;
      }
      RenderPhase();
    }

    private void Update()
    {
      if (App == null)
      {
        return;
      }
      var now = Time.unscaledTime;
      var live = _phase == Phase.Starting || _phase == Phase.GettingReady || _phase == Phase.Countdown || _phase == Phase.Active;
      var gotFrame = live && App.Pipeline.Runner.TryGetLatestFrame(_frame, ref _frameVersion);
      if (gotFrame)
      {
        if (_frame.HasPose)
        {
          _lastPoseTime = now;
          _smoother.Apply(_frame);
        }
        App.Overlay.ProjectToScreen(_frame);
        _poseHold.Observe(_frame, now);
        if (_phase != Phase.Starting)
        {
          App.Debug.Observe(_frame, App.Pipeline.Runner, _exercise, _phase == Phase.Active ? _tracker : null,
            _phase == Phase.GettingReady ? _lastFraming : null);
        }
      }
      // Debounced: one dropped detection mustn't abort the countdown or blink the overlay off.
      var poseVisible = now - _lastPoseTime < _trackingLostSeconds;

      switch (_phase)
      {
        case Phase.Starting:
          UpdateStarting();
          break;
        case Phase.GettingReady:
          UpdateGettingReady(now, gotFrame);
          break;
        case Phase.Countdown:
          UpdateCountdown(now, gotFrame, poseVisible);
          break;
        case Phase.Active:
          UpdateActive(now, gotFrame);
          break;
      }
      AnimateView(now);
    }

    private void UpdateStarting()
    {
      var pipeline = App.Pipeline;
      if (pipeline.IsRunning)
      {
        Enter(Phase.GettingReady);
        return;
      }
      if (pipeline.CurrentStatus == ExercisePipeline.Status.Failed)
      {
        if (pipeline.Failure == PipelineFailure.PermissionDenied)
        {
          Enter(Phase.Permission);
        }
        else
        {
          Enter(Phase.Problem);
        }
        return;
      }
      RenderStarting(pipeline.Stage);
    }

    private void UpdateGettingReady(float now, bool gotFrame)
    {
      if (!App.Pipeline.IsRunning)
      {
        Enter(Phase.Starting);
        return;
      }
      if (now - _lastBrightnessCheck >= 0.5f)
      {
        _lastBrightnessCheck = now;
        var brightness = App.Pipeline.SampleBrightness();
        _tooDark = brightness >= 0f && brightness < _minBrightness;
      }

      var result = FramingCheck.Evaluate(_poseHold.Current(now), _exercise.Framing, _exercise.View,
        new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height));
      _lastFraming = result;
      ShowSkeleton(now, gotFrame, null, false);

      var ok = result.Ok && !_tooDark;
      if (ok)
      {
        if (_framingOkSince < 0f)
        {
          _framingOkSince = now;
        }
        if (now - _framingOkSince >= _framingHoldSeconds)
        {
          _resuming = false;
          Enter(Phase.Countdown);
          return;
        }
      }
      else
      {
        _framingOkSince = -1f;
      }
      RenderChecklist(result, _tooDark);
    }

    private void UpdateCountdown(float now, bool gotFrame, bool poseVisible)
    {
      if (!_resuming && !poseVisible)
      {
        Enter(Phase.GettingReady);
        return;
      }
      ShowSkeleton(now, gotFrame, null, false);
      var remaining = _countdownSeconds - (now - _phaseEnteredAt);
      if (remaining <= 0f)
      {
        if (_resuming && _tracker != null)
        {
          _resuming = false;
          // The paused time isn't part of the set: a no-pose frame breaks the tracker's time
          // continuity, so hold time and rep timing don't bridge the pause.
          _frame.HasPose = false;
          _tracker.Update(_frame);
          App.Audio.PlayGo();
          Enter(Phase.Active);
        }
        else
        {
          StartSession();
        }
        return;
      }
      var number = Mathf.CeilToInt(remaining);
      if (number != _lastCountdownNumber)
      {
        _lastCountdownNumber = number;
        App.Audio.PlayCountdownBeep();
        RenderCountdownNumber(number);
      }
    }

    private void StartSession()
    {
      DetachTracker();
      _tracker = new ExerciseSessionTracker(_exercise);
      _tracker.EventRaised += OnTrackerEvent;
      _sessionStartUtc = DateTime.UtcNow;
      _sessionId = Guid.NewGuid().ToString("N");
      _activeSeconds = 0f;
      _finishPending = false;
      _lastHoldBeepSecond = -1;
      _flashUntil = 0f;
      _bannerUntil = 0f;
      _poseLostAlerted = false;
      _lastAlertAt.Clear();
      App.Audio.PlayGo();
      Enter(Phase.Active);
    }

    private void UpdateActive(float now, bool gotFrame)
    {
      _activeSeconds += Time.unscaledDeltaTime;
      if (gotFrame)
      {
        // Including no-pose frames: they tell the tracker not to bridge the gap into hold time.
        _tracker.Update(_frame);
      }
      ShowSkeleton(now, gotFrame, _tracker.ActiveFaultJoints, _tracker.InPosition);
      if (_finishPending)
      {
        FinishSession();
        return;
      }

      // Pose lost: the tracker already ignores no-pose frames (counting pauses); alert once.
      var lostFor = now - _lastPoseTime;
      var lost = lostFor > _trackingLostSeconds;
      if (lostFor > _poseLostAlertSeconds && !_poseLostAlerted)
      {
        _poseLostAlerted = true;
        App.Audio.PlayPoseLost();
        if (UserSettings.SpeakCues)
        {
          App.Speaker.SpeakNow(Strings.T("session.speak.lost"));
        }
      }
      else if (!lost && _poseLostAlerted)
      {
        _poseLostAlerted = false;
        App.Audio.PlayCorrected();
      }

      UpdateHoldBeeps();

      // A fault that isn't corrected is re-alerted, no more often than the cooldown.
      var activeCue = _tracker.ActiveCue;
      if (activeCue != null && _tracker.InPosition && !lost)
      {
        RaiseAlert(activeCue, vibrate: false);
      }
      var banner = lost ? Strings.T("session.lost")
        : activeCue ?? (now < _bannerUntil ? _bannerMessage : !_tracker.InPosition && !string.IsNullOrEmpty(_exercise.PositionHint) ? _exercise.PositionHint : null);
      RenderActive(now, lost, activeCue, banner);
    }

    private void UpdateHoldBeeps()
    {
      if (_exercise.Mode != ExerciseMode.Hold)
      {
        return;
      }
      // Beep every 10 s held, and every second of the last 5.
      var whole = Mathf.FloorToInt(_tracker.HoldSeconds);
      var target = Mathf.RoundToInt(_exercise.TargetHoldSeconds);
      if (whole > _lastHoldBeepSecond && whole > 0)
      {
        _lastHoldBeepSecond = whole;
        if (target > 0 && whole >= target - 5 && whole < target)
        {
          App.Audio.PlayHoldTick(final: true);
        }
        else if (whole % 10 == 0)
        {
          App.Audio.PlayHoldTick(final: false);
        }
      }
    }

    private void OnTrackerEvent(TrackerEvent e)
    {
      switch (e.Kind)
      {
        case TrackerEventKind.RepCompleted:
          Flash(Strings.F(e.GoodRep ? "session.rep.good" : "session.rep.check", e.RepCount), e.GoodRep);
          App.Audio.PlayRepTick(e.RepCount);
          App.Haptics.Tick();
          if (e.GoodRep)
          {
            App.Glow.Pulse(Theme.Current.good);
          }
          // Alerts take priority: skip the spoken count right after a correction was played/spoken.
          if (UserSettings.SpeakCounts && !App.Audio.AlertRecentlyPlayed && Time.unscaledTime - App.Speaker.LastSpokeAt > 1.2f)
          {
            App.Speaker.SpeakNow(e.RepCount.ToString(System.Globalization.CultureInfo.InvariantCulture), false);
          }
          break;
        case TrackerEventKind.PartialRep:
          if (!string.IsNullOrEmpty(e.Message))
          {
            Flash(e.Message, false);
            RaiseAlert(e.Message, vibrate: false);
          }
          break;
        case TrackerEventKind.FaultStarted:
          RaiseAlert(e.Message, vibrate: true);
          break;
        case TrackerEventKind.FaultCleared:
          App.Audio.PlayCorrected();
          break;
        case TrackerEventKind.TargetReached:
          App.Audio.PlaySetComplete();
          App.Haptics.Success();
          App.Speaker.SpeakNow(Strings.T("session.speak.done"), true);
          _finishPending = true;
          break;
      }
    }

    /// <summary>
    ///   A form problem: alert sound (distinct from the rep tick), red banner and edge glow,
    ///   optional spoken cue and vibration. Sound/voice for the same cue isn't repeated within the
    ///   cooldown; the banner and red joints show whenever the fault is active.
    /// </summary>
    private void RaiseAlert(string cue, bool vibrate)
    {
      var now = Time.unscaledTime;
      _bannerMessage = cue;
      _bannerUntil = Mathf.Max(_bannerUntil, now + _bannerMinSeconds);
      if (_lastAlertAt.TryGetValue(cue, out var last) && now - last < _faultAlertCooldownSeconds)
      {
        return;
      }
      _lastAlertAt[cue] = now;
      App.Audio.PlayAlert();
      if (UserSettings.SpeakCues)
      {
        // Interrupts any count being spoken: one cue at a time, corrections first.
        App.Speaker.SpeakNow(cue, true);
      }
      if (vibrate)
      {
        App.Haptics.Fault();
      }
    }

    private void Flash(string message, bool good)
    {
      _flashMessage = message;
      _flashGood = good;
      _flashUntil = Time.unscaledTime + _flashSeconds;
    }

    // Pause / resume / finish -----------------------------------------------------------------

    private void Pause(bool background)
    {
      if (_phase != Phase.Active && !(_phase == Phase.Countdown && _resuming))
      {
        return;
      }
      _pausedByBackground = background;
      App.Overlay.Hide();
      Enter(Phase.Paused);
    }

    private void Resume()
    {
      if (_phase != Phase.Paused || _tracker == null)
      {
        return;
      }
      App.Dialog.Dismiss();
      _resuming = true;
      _lastPoseTime = float.NegativeInfinity;
      Enter(Phase.Countdown);
    }

    private void ConfirmEnd()
    {
      App.Dialog.Show(Strings.T("session.endConfirm.title"), Strings.T("session.endConfirm.body"), Strings.T("session.endConfirm.ok"),
        ButtonKind.Danger, FinishSession, Strings.T("common.cancel"));
    }

    private void FinishSession()
    {
      if (_tracker == null)
      {
        App.Nav.Back();
        return;
      }
      // Every started session is saved, including ones stopped early.
      var record = BuildRecord(_tracker.IsComplete ? SessionStatus.Completed : SessionStatus.StoppedEarly);
      DetachTracker();
      App.LastSession = record;
      App.LastSessionSaved = App.History.Save(record);
      App.Nav.Replace(ScreenId.Summary);
    }

    private SessionRecord BuildRecord(string status) => SessionRecord.FromTracker(_tracker, _sessionId, _sessionStartUtc, DateTime.UtcNow,
      _activeSeconds, status, App.Pipeline.Facing == CameraFacing.Front ? "front" : "rear", Application.version);

    /// <summary>
    ///   Android may kill a backgrounded app without OnApplicationQuit, so an in-progress session is
    ///   saved (as stopped early) and paused whenever the app is paused. Finishing later updates the
    ///   same record (same sessionId) instead of adding a second one.
    /// </summary>
    private void OnApplicationPause(bool paused)
    {
      if (!paused || !isActiveAndEnabled || !SetInProgress)
      {
        return;
      }
      App.History.Save(BuildRecord(SessionStatus.StoppedEarly));
      if (_phase != Phase.Paused)
      {
        Pause(true);
      }
    }

    private void OnApplicationQuit()
    {
      if (SetInProgress)
      {
        App.History.Save(BuildRecord(SessionStatus.StoppedEarly));
      }
    }

    private void OnVoiceCommand(VoiceCommand command)
    {
      switch (command)
      {
        case VoiceCommand.Pause:
          Pause(false);
          break;
        case VoiceCommand.Resume:
          Resume();
          break;
        case VoiceCommand.Stop:
          if (SetInProgress)
          {
            FinishSession();
          }
          break;
      }
    }

    private void DetachTracker()
    {
      if (_tracker != null)
      {
        _tracker.EventRaised -= OnTrackerEvent;
        _tracker = null;
      }
    }

    private void ResetPose()
    {
      App.Overlay.Hide();
      _frame.HasPose = false;
      _lastPoseTime = float.NegativeInfinity;
      _smoother.Reset();
      _poseHold.Clear();
    }

    /// <summary>Redraws on each new frame, and hides the skeleton once the pose has been gone past the grace period.</summary>
    private void ShowSkeleton(float now, bool gotFrame, IReadOnlyCollection<PoseLandmark> badJoints, bool assessing)
    {
      var pose = _poseHold.Current(now);
      if (pose == null)
      {
        App.Overlay.Hide();
      }
      else if (gotFrame)
      {
        App.Overlay.Show(pose, badJoints, assessing);
      }
    }
  }
}
