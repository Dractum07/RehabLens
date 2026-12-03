using System;
using System.Globalization;
using System.IO;
using System.Text;
using RehabLens.Core;
using RehabLens.Pose;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   Hidden debug view for tuning on a device (toggle: tap the session title bar 5 times).
  ///   Shows render FPS, pose results per second, inference latency, every metric the exercise
  ///   uses with its live value and allowed range, the rep state machine, landmark visibility and
  ///   framing size. "Record landmarks" saves the frames exactly as the tracker sees them to
  ///   persistentDataPath/recordings/*.rlrec (pull with adb), for replay tests and threshold tuning.
  ///   Text is rebuilt only while visible, 4 times a second. The panel is built in code by
  ///   <see cref="Attach" /> on the session screen.
  /// </summary>
  public class DebugOverlay : MonoBehaviour
  {
    private GameObject _panel;
    private TextMeshProUGUI _text;
    private Button _recordButton;
    [SerializeField] private float _refreshSeconds = 0.25f;
    [SerializeField] private int _maxRecordedFrames = 30 * 180;

    private readonly StringBuilder _sb = new StringBuilder(2048);
    private PoseFrame _frame;
    private ExerciseDefinition _exercise;
    private ExerciseSessionTracker _tracker;
    private RehabPoseLandmarkerRunner _runner;
    private FramingResult _framing;
    private bool _hasFraming;
    private float _latencyMs;
    private float _fps = 30f;
    private float _poseRate;
    private long _lastResultCount;
    private float _lastRateTime;
    private float _lastRefresh;
    private LandmarkRecording _recording;
    private string _lastSaved;

    public bool IsRecording => _recording != null;

    /// <summary>Builds the (hidden) panel under <paramref name="parent" />.</summary>
    public void Attach(RectTransform parent)
    {
      var t = Theme.Current;
      var panel = Ui.Box(parent, "Debug Panel", new Color(0f, 0f, 0f, 0.72f), t.radiusSmall, true);
      Ui.Fill(panel.rectTransform, 8f, 200f, 8f, 150f);
      _panel = panel.gameObject;
      _text = Ui.Label(panel.transform, "", TextStyle.Caption, Color.white);
      Ui.Fill(_text.rectTransform, 12f, 72f, 12f, 12f);
      _text.GetComponent<ScaledText>().Sp = 11f;
      _text.overflowMode = TextOverflowModes.Truncate;
      _recordButton = Ui.Button(panel.transform, "Record landmarks", ButtonKind.Secondary, ToggleRecording, Icon.None, 48f);
      var rt = (RectTransform)_recordButton.transform;
      rt.anchorMin = new Vector2(0.45f, 0f);
      rt.anchorMax = new Vector2(1f, 0f);
      rt.pivot = new Vector2(0.5f, 0f);
      rt.offsetMin = new Vector2(0f, t.Dp(12f));
      rt.offsetMax = new Vector2(-t.Dp(12f), t.Dp(60f));
      _panel.SetActive(false);
    }

    public void Toggle()
    {
      if (_panel == null)
      {
        return;
      }
      _panel.SetActive(!_panel.activeSelf);
      _panel.transform.SetAsLastSibling();
      _lastRefresh = 0f;
    }

    public void Hide()
    {
      if (_panel != null)
      {
        _panel.SetActive(false);
      }
    }

    /// <summary>Called by the app for every new frame, after smoothing and screen projection.</summary>
    public void Observe(PoseFrame frame, RehabPoseLandmarkerRunner runner, ExerciseDefinition exercise, ExerciseSessionTracker tracker,
      FramingResult? framing)
    {
      _frame = frame;
      _runner = runner;
      _exercise = exercise;
      _tracker = tracker;
      _hasFraming = framing.HasValue;
      if (framing.HasValue)
      {
        _framing = framing.Value;
      }
      if (runner != null && frame.HasPose)
      {
        var latency = runner.NowMillisec - (float)(frame.Timestamp * 1000.0);
        _latencyMs = Mathf.Lerp(_latencyMs, latency, 0.2f);
      }
      if (_recording != null)
      {
        _recording.Add(frame);
        if (_recording.frames.Count >= _maxRecordedFrames)
        {
          SaveRecording();
        }
      }
    }

    /// <summary>Saves any recording in progress (the exercise screen is closing).</summary>
    public void StopRecording()
    {
      if (_recording != null)
      {
        SaveRecording();
      }
    }

    private void ToggleRecording()
    {
      if (_recording != null)
      {
        SaveRecording();
        return;
      }
      _recording = new LandmarkRecording
      {
        exerciseId = _exercise?.Id ?? "",
        device = SystemInfo.deviceModel,
        appVersion = Application.version,
        recordedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
        screenWidth = UnityEngine.Screen.width,
        screenHeight = UnityEngine.Screen.height,
      };
      SetRecordLabel("Stop & save");
    }

    private void SaveRecording()
    {
      var recording = _recording;
      _recording = null;
      SetRecordLabel("Record landmarks");
      if (recording == null || recording.frames.Count == 0)
      {
        return;
      }
      try
      {
        var dir = Path.Combine(Application.persistentDataPath, "recordings");
        Directory.CreateDirectory(dir);
        var name = $"{(string.IsNullOrEmpty(recording.exerciseId) ? "pose" : recording.exerciseId)}_{DateTime.Now:yyyyMMdd-HHmmss}{LandmarkRecording.Extension}";
        var path = Path.Combine(dir, name);
        recording.Save(path);
        _lastSaved = $"{name} ({recording.frames.Count} frames)";
        Debug.Log($"[DebugOverlay] Saved landmark recording to {path}");
      }
      catch (Exception e)
      {
        _lastSaved = "save failed: " + e.Message;
        Debug.LogException(e);
      }
    }

    private void SetRecordLabel(string label)
    {
      if (_recordButton != null)
      {
        Ui.SetButtonLabel(_recordButton, label);
      }
    }

    private void Update()
    {
      var dt = Time.unscaledDeltaTime;
      if (dt > 0f)
      {
        _fps = Mathf.Lerp(_fps, 1f / dt, 0.05f);
      }
      var now = Time.unscaledTime;
      if (_runner != null && now - _lastRateTime >= 1f)
      {
        var count = _runner.ResultCount;
        _poseRate = (count - _lastResultCount) / Mathf.Max(0.001f, now - _lastRateTime);
        _lastResultCount = count;
        _lastRateTime = now;
      }
      if (_panel == null || !_panel.activeSelf || now - _lastRefresh < _refreshSeconds)
      {
        return;
      }
      _lastRefresh = now;
      _text.text = BuildText();
    }

    private string BuildText()
    {
      var sb = _sb;
      sb.Clear();
      sb.Append("FPS ").Append(_fps.ToString("0.0", CultureInfo.InvariantCulture))
        .Append("  |  pose ").Append(_poseRate.ToString("0.0", CultureInfo.InvariantCulture)).Append("/s")
        .Append("  |  latency ").Append(_latencyMs.ToString("0", CultureInfo.InvariantCulture)).AppendLine(" ms");

      if (_frame == null || _exercise == null)
      {
        sb.AppendLine("No exercise running.");
        return Finish(sb);
      }
      sb.Append("Pose: ").Append(_frame.HasPose ? "tracked" : "LOST").Append("   screen: ").AppendLine(_frame.HasScreen ? "yes" : "no");
      if (_hasFraming)
      {
        sb.Append("Framing: ").Append(_framing.Issue).Append("  body ").Append((_framing.BodyFraction * 100f).ToString("0", CultureInfo.InvariantCulture)).AppendLine("% of frame");
      }

      if (_tracker != null)
      {
        sb.Append("State: ").Append(_tracker.Phase);
        for (var i = 0; i < _tracker.CounterCount; i++)
        {
          sb.Append(i == 0 ? "  [" : " ").Append(_tracker.CounterPhase(i));
          if (i == _tracker.CounterCount - 1)
          {
            sb.Append(']');
          }
        }
        sb.Append("  in position: ").AppendLine(_tracker.InPosition ? "yes" : "no");
        sb.Append("Reps ").Append(_tracker.Reps).Append(" (clean ").Append(_tracker.GoodReps).Append(", partial ").Append(_tracker.PartialReps)
          .Append(")  hold ").Append(_tracker.HoldSeconds.ToString("0.0", CultureInfo.InvariantCulture)).AppendLine("s");
      }

      AppendMetric(sb, "primary", _exercise.Primary, _exercise.Mode == ExerciseMode.Reps ? _exercise.RestThreshold : float.NaN,
        _exercise.Mode == ExerciseMode.Reps ? _exercise.PeakThreshold : float.NaN, "rest", "peak");
      foreach (var check in _exercise.PeakChecks)
      {
        AppendMetric(sb, "peak check", check.Metric, check.Min, check.Max, "min", "max");
      }
      foreach (var check in _exercise.RestChecks)
      {
        AppendMetric(sb, "rest check", check.Metric, check.Min, check.Max, "min", "max");
      }
      foreach (var check in _exercise.PositionChecks)
      {
        AppendMetric(sb, "position", check.Metric, check.Min, check.Max, "min", "max");
      }
      foreach (var rule in _exercise.FormRules)
      {
        AppendMetric(sb, rule.Id, rule.Range.Metric, rule.Range.Min, rule.Range.Max, "min", "max");
      }

      var minVisibility = 1f;
      foreach (var joint in _exercise.Primary.AllJoints)
      {
        minVisibility = Mathf.Min(minVisibility, _frame.Visibility[(int)joint]);
      }
      sb.Append("Primary joints min visibility: ").AppendLine(minVisibility.ToString("0.00", CultureInfo.InvariantCulture));
      return Finish(sb);
    }

    private string Finish(StringBuilder sb)
    {
      if (_recording != null)
      {
        sb.Append("<color=#ff6666>REC ").Append(_recording.frames.Count).AppendLine(" frames</color>");
      }
      else if (!string.IsNullOrEmpty(_lastSaved))
      {
        sb.Append("Saved: ").AppendLine(_lastSaved);
      }
      return sb.ToString();
    }

    private void AppendMetric(StringBuilder sb, string label, Metric metric, float lo, float hi, string loName, string hiName)
    {
      sb.Append(label).Append(": ");
      if (MetricEvaluator.TryEvaluate(metric, _frame, out var value))
      {
        var inRange = float.IsNaN(lo) || (value >= Mathf.Min(lo, hi) && value <= Mathf.Max(lo, hi));
        sb.Append(value.ToString(Mathf.Abs(value) < 10f ? "0.00" : "0.0", CultureInfo.InvariantCulture));
        if (!float.IsNaN(lo))
        {
          sb.Append("  (").Append(loName).Append(' ').Append(lo.ToString("0.##", CultureInfo.InvariantCulture))
            .Append(", ").Append(hiName).Append(' ').Append(hi.ToString("0.##", CultureInfo.InvariantCulture)).Append(')');
          if (label != "primary")
          {
            sb.Append(inRange ? "  ok" : "  <color=#ff6666>OUT</color>");
          }
        }
      }
      else
      {
        sb.Append("<color=#ffcc66>not measurable</color>");
      }
      sb.Append("  ").Append(metric.Type).AppendLine();
    }
  }
}
