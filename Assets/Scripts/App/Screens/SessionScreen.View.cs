using System.Globalization;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   Session screen layout, kept clear of the middle where the person is: title bar and status
  ///   pill on a top gradient, the fault banner under them, the progress ring (readable from 3 m)
  ///   bottom-left and pause bottom-right on a bottom gradient. Getting ready shows a framing guide
  ///   and a live checklist; full-screen panels cover permission, start-up, failure and pause.
  ///   Everything per-frame only touches a component when its value changes (no per-frame allocation).
  /// </summary>
  public partial class SessionScreen
  {
    private sealed class CheckRow
    {
      public IconGraphic Icon;
      public TextMeshProUGUI Label;
      public int State = -2;
    }

    private enum Pill { None, Good, Fix, Position, Lost, FlashGood, FlashWarn }

    private static readonly string[] AngleText = BuildAngleText();
    // "ready.issue.<FramingIssue>" keys, built once (the checklist renders every frame).
    private static readonly string[] IssueKeys = BuildIssueKeys();

    private Image _topShade;
    private Image _bottomShade;
    private TextMeshProUGUI _title;
    private Image _angleChip;
    private TextMeshProUGUI _angleText;
    private Button _flipButton;
    private Image _statusPill;
    private IconGraphic _statusIcon;
    private TextMeshProUGUI _statusText;
    private Image _banner;
    private TextMeshProUGUI _bannerText;
    private FrameGuideGraphic _guide;
    private GameObject _checklist;
    private TextMeshProUGUI _checkMessage;
    private TextMeshProUGUI _checkHint;
    private readonly CheckRow[] _rows = new CheckRow[4];
    private RectTransform _countdown;
    private TextMeshProUGUI _countdownNumber;
    private TextMeshProUGUI _countdownCaption;
    private RectTransform _ringGroup;
    private ProgressRing _ring;
    private ProgressRing _depthRing;
    private AnimatedCounter _counter;
    private TextMeshProUGUI _counterCaption;
    private Button _pauseButton;
    private TextMeshProUGUI _voiceHint;
    private GameObject _pausedPanel;
    private TextMeshProUGUI _pausedBody;
    private TextMeshProUGUI _pausedNote;
    private GameObject _statePanel;
    private IconGraphic _stateIcon;
    private Image _stateBadge;
    private TextMeshProUGUI _stateTitle;
    private TextMeshProUGUI _stateMessage;
    private RectTransform _stateButtons;
    private ProgressRing _spinner;

    private Pill _pill = Pill.None;
    private int _shownAngle = int.MinValue;
    private int _shownCount = int.MinValue;
    private string _shownBanner;
    private bool _faultGlow;
    private bool _lostGlow;
    private int _shownStage = -1;

    protected override void Build()
    {
      var t = Theme.Current;

      // Gradients over the camera image, extending under the system bars.
      _topShade = Ui.Box(Root, "Top Shade", t.cameraBar);
      _topShade.sprite = UiSprites.GradientDown;
      Ui.Strip(_topShade.rectTransform, true, 190f, -48f);
      _bottomShade = Ui.Box(Root, "Bottom Shade", t.cameraBar);
      _bottomShade.sprite = UiSprites.GradientUp;
      Ui.Strip(_bottomShade.rectTransform, false, 260f, -48f);

      _guide = Ui.Rect(Root, "Frame Guide").gameObject.AddComponent<FrameGuideGraphic>();

      // Top bar: close, title (5 taps: debug), angle chip, flip camera.
      var bar = Ui.HStack(Root, "Top Bar", 8f, 8f, 0f, TextAnchor.MiddleLeft);
      Ui.Strip((RectTransform)bar.transform, true, ScreenChrome.TopBarDp);
      Ui.IconButton(bar.transform, Icon.Close, Strings.T("common.close"), OnClosePressed, Theme.WithAlpha(Color.black, 0.35f), Color.white);
      _title = Ui.Label(bar.transform, "", TextStyle.Heading, Color.white, TextAlignmentOptions.Left, "Title");
      _title.textWrappingMode = TextWrappingModes.NoWrap;
      _title.overflowMode = TextOverflowModes.Ellipsis;
      _title.raycastTarget = true;
      Ui.Size(_title, -1f, 48f, 1f);
      _title.gameObject.AddComponent<DebugToggleHotspot>().Overlay = App.Debug;
      _angleChip = Ui.Chip(bar.transform, "", Icon.Target, Theme.WithAlpha(Color.black, 0.45f), Color.white);
      _angleText = _angleChip.GetComponentInChildren<TextMeshProUGUI>();
      _flipButton = Ui.IconButton(bar.transform, Icon.CameraFlip, Strings.T("ready.flip"), SwitchCamera, Theme.WithAlpha(Color.black, 0.35f), Color.white);

      // Status pill.
      _statusPill = Ui.Box(Root, "Status Pill", t.surface, 24f);
      Ui.Place(_statusPill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(0f, 48f));
      var pillRow = _statusPill.gameObject.AddComponent<HorizontalLayoutGroup>();
      pillRow.padding = Ui.Pad(18f, 0f);
      pillRow.spacing = t.Dp(8f);
      pillRow.childAlignment = TextAnchor.MiddleCenter;
      pillRow.childControlWidth = true;
      pillRow.childControlHeight = true;
      pillRow.childForceExpandWidth = false;
      _statusPill.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
      _statusIcon = Ui.IconView(_statusPill.transform, Icon.Check, 24f, Color.white);
      _statusText = Ui.Label(_statusPill.transform, "", TextStyle.Heading, Color.white, TextAlignmentOptions.Center);
      _statusText.textWrappingMode = TextWrappingModes.NoWrap;

      // Fault banner: big, icon + text, white on strong red (≥ 4.5:1).
      _banner = Ui.Box(Root, "Fault Banner", t.badStrong, t.radius);
      var brt = _banner.rectTransform;
      brt.anchorMin = new Vector2(0f, 1f);
      brt.anchorMax = new Vector2(1f, 1f);
      brt.pivot = new Vector2(0.5f, 1f);
      brt.offsetMin = new Vector2(t.Dp(16f), 0f);
      brt.offsetMax = new Vector2(-t.Dp(16f), -t.Dp(132f));
      var bannerRow = _banner.gameObject.AddComponent<HorizontalLayoutGroup>();
      bannerRow.padding = Ui.Pad(16f, 14f);
      bannerRow.spacing = t.Dp(14f);
      bannerRow.childAlignment = TextAnchor.MiddleLeft;
      bannerRow.childControlWidth = true;
      bannerRow.childControlHeight = true;
      bannerRow.childForceExpandWidth = false;
      _banner.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
      Ui.IconView(_banner.transform, Icon.Warning, 36f, Color.white);
      _bannerText = Ui.Label(_banner.transform, "", TextStyle.Heading, Color.white);
      Ui.Size(_bannerText, -1f, -1f, 1f);

      BuildChecklist(t);
      BuildCountdown(t);
      BuildRing(t);

      _pauseButton = Ui.IconButton(Root, Icon.Pause, Strings.T("common.pause"), () => Pause(false), Theme.WithAlpha(Color.black, 0.5f), Color.white, 72f, 34f);
      Ui.Place((RectTransform)_pauseButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 24f), new Vector2(72f, 72f));
      _voiceHint = Ui.Label(Root, Strings.T("session.voiceHint"), TextStyle.Caption, Color.white, TextAlignmentOptions.Right, "Voice Hint");
      Ui.Place(_voiceHint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 104f), new Vector2(200f, 24f));

      BuildPausedPanel(t);
      BuildStatePanel(t);
      App.Debug.Attach(Root);
    }

    private void BuildChecklist(Theme t)
    {
      var card = Ui.Card(Root, "Checklist", Theme.WithAlpha(t.background, 0.88f), 16f, 10f);
      var rt = (RectTransform)card.transform;
      rt.anchorMin = new Vector2(0f, 0f);
      rt.anchorMax = new Vector2(1f, 0f);
      rt.pivot = new Vector2(0.5f, 0f);
      rt.offsetMin = new Vector2(t.Dp(12f), t.Dp(12f));
      rt.offsetMax = new Vector2(-t.Dp(12f), t.Dp(12f));
      card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
      _checklist = card.gameObject;
      _checkMessage = Ui.Label(card.transform, "", TextStyle.Heading);
      for (var i = 0; i < _rows.Length; i++)
      {
        var row = Ui.HStack(card.transform, "Row " + i, 12f, 0f, 2f, TextAnchor.MiddleLeft);
        var icon = Ui.IconView(row.transform, Icon.Check, 26f, t.textMuted);
        var label = Ui.Label(row.transform, "", TextStyle.Body);
        Ui.Size(label, -1f, -1f, 1f);
        _rows[i] = new CheckRow { Icon = icon, Label = label };
      }
      _checkHint = Ui.Label(card.transform, "", TextStyle.Caption);
    }

    private void BuildCountdown(Theme t)
    {
      var disc = Ui.Circle(Root, "Countdown", Theme.WithAlpha(Color.black, 0.45f), 0f);
      _countdown = disc.rectTransform;
      Ui.Place(_countdown, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 220f));
      _countdownNumber = Ui.Label(_countdown, "3", TextStyle.Display, Color.white, TextAlignmentOptions.Center, "Number");
      _countdownNumber.GetComponent<ScaledText>().Sp = 110f;
      Ui.Fill(_countdownNumber.rectTransform, 0f, 30f, 0f, 0f);
      _countdownCaption = Ui.Label(_countdown, "", TextStyle.BodyStrong, Color.white, TextAlignmentOptions.Center, "Caption");
      Ui.Place(_countdownCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(200f, 28f));
    }

    private void BuildRing(Theme t)
    {
      var group = Ui.Circle(Root, "Progress", Theme.WithAlpha(Color.black, 0.5f), 0f);
      _ringGroup = group.rectTransform;
      Ui.Place(_ringGroup, Vector2.zero, Vector2.zero, new Vector2(16f, 16f), new Vector2(164f, 164f));
      _ring = Ui.Rect(_ringGroup, "Ring").gameObject.AddComponent<ProgressRing>();
      Ui.Fill(_ring.rectTransform);
      _ring.Thickness = 2.2f;
      _ring.FillColor = t.good;
      _depthRing = Ui.Rect(_ringGroup, "Depth").gameObject.AddComponent<ProgressRing>();
      Ui.Fill(_depthRing.rectTransform, 22f, 22f, 22f, 22f);
      _depthRing.Thickness = 1.1f;
      _depthRing.FillColor = t.primary;
      _depthRing.TrackColor = new Color(1f, 1f, 1f, 0.08f);
      var number = Ui.Label(_ringGroup, "0", TextStyle.Counter, Color.white, TextAlignmentOptions.Center, "Count");
      number.GetComponent<ScaledText>().Sp = 54f;
      Ui.Fill(number.rectTransform, 0f, 26f, 0f, 10f);
      _counter = number.gameObject.AddComponent<AnimatedCounter>();
      _counterCaption = Ui.Label(_ringGroup, "", TextStyle.BodyStrong, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, "Caption");
      Ui.Place(_counterCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(140f, 24f));
    }

    private void BuildPausedPanel(Theme t)
    {
      var scrim = Ui.Box(Root, "Paused", Theme.WithAlpha(Color.black, 0.6f), 0f, true);
      Ui.Fill(scrim.rectTransform, 0f, -48f, 0f, -48f);
      _pausedPanel = scrim.gameObject;
      var card = Ui.Card(scrim.transform, "Card", t.surfaceRaised, 24f, 14f);
      var rt = (RectTransform)card.transform;
      rt.anchorMin = new Vector2(0f, 0.5f);
      rt.anchorMax = new Vector2(1f, 0.5f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.offsetMin = new Vector2(t.Dp(24f), 0f);
      rt.offsetMax = new Vector2(-t.Dp(24f), 0f);
      card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
      var head = Ui.HStack(card.transform, "Head", 12f);
      Ui.IconView(head.transform, Icon.Pause, 32f, t.primary);
      Ui.Label(head.transform, Strings.T("session.paused"), TextStyle.Title);
      _pausedBody = Ui.Label(card.transform, "", TextStyle.Body);
      _pausedNote = Ui.Label(card.transform, "", TextStyle.Caption);
      Ui.Spacer(card.transform, 4f);
      Ui.Button(card.transform, Strings.T("session.resume"), ButtonKind.Primary, Resume, Icon.Play, 60f);
      Ui.Button(card.transform, Strings.T("session.end"), ButtonKind.Danger, FinishSession, Icon.Stop, 52f);
      _pausedPanel.SetActive(false);
    }

    private void BuildStatePanel(Theme t)
    {
      var bg = Ui.Box(Root, "State Panel", t.background, 0f, true);
      Ui.Fill(bg.rectTransform, 0f, -48f, 0f, -48f);
      _statePanel = bg.gameObject;
      var close = Ui.IconButton(bg.transform, Icon.Back, Strings.T("common.back"), () => App.Nav.Back());
      Ui.Place((RectTransform)close.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -56f), new Vector2(48f, 48f));

      var column = Ui.VStack(bg.transform, "Column", 16f, 24f, 0f);
      column.childAlignment = TextAnchor.MiddleCenter;
      Ui.Fill((RectTransform)column.transform, 0f, 48f, 0f, 48f);
      Ui.Spacer(column.transform, 0f, true);
      _stateBadge = Ui.Circle(column.transform, "Badge", Theme.WithAlpha(t.primary, 0.16f), 112f);
      _stateBadge.GetComponent<LayoutElement>().flexibleWidth = 0f;
      column.childForceExpandWidth = false;
      _stateIcon = Ui.IconView(_stateBadge.transform, Icon.Camera, 56f, t.primary);
      Ui.Place(_stateIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
      _spinner = Ui.Rect(_stateBadge.transform, "Spinner").gameObject.AddComponent<ProgressRing>();
      Ui.Fill(_spinner.rectTransform, -6f, -6f, -6f, -6f);
      _spinner.Thickness = 1.2f;
      _spinner.FillColor = t.primary;
      _spinner.TrackColor = Color.clear;
      _spinner.SetImmediate(0.28f);
      _stateTitle = Ui.Label(column.transform, "", TextStyle.Title, t.text, TextAlignmentOptions.Center);
      _stateMessage = Ui.Label(column.transform, "", TextStyle.Body, t.textMuted, TextAlignmentOptions.Center);
      Ui.Size(_stateTitle, 340f, -1f);
      Ui.Size(_stateMessage, 340f, -1f);
      var buttons = Ui.VStack(column.transform, "Buttons", 12f);
      Ui.Size(buttons, 320f, -1f);
      _stateButtons = (RectTransform)buttons.transform;
      Ui.Spacer(column.transform, 0f, true);
      _statePanel.SetActive(false);
    }

    // Rendering -------------------------------------------------------------------------------

    private void PrepareView()
    {
      var t = Theme.Current;
      _title.text = _exercise.DisplayName;
      var lying = _exercise.Framing == FramingMode.Lying;
      _guide.Lying = lying;
      var grt = _guide.rectTransform;
      grt.anchorMin = lying ? new Vector2(0.04f, 0.36f) : new Vector2(0.14f, 0.3f);
      grt.anchorMax = lying ? new Vector2(0.96f, 0.68f) : new Vector2(0.86f, 0.86f);
      grt.offsetMin = grt.offsetMax = Vector2.zero;
      _rows[0].Label.text = Strings.T("ready.light");
      _rows[1].Label.text = Strings.T(_exercise.Framing == FramingMode.UpperBody ? "ready.body.upper" : lying ? "ready.body.lying" : "ready.body.full");
      _rows[2].Label.text = Strings.T("ready.distance");
      _rows[3].Label.text = Strings.T(_exercise.View == CameraView.Side ? "ready.angle.side" : _exercise.View == CameraView.Front ? "ready.angle.front" : "ready.angle.any");
      foreach (var row in _rows)
      {
        row.State = -2;
      }
      _checkHint.text = _exercise.CameraHint;
      _counterCaption.text = _exercise.Mode == ExerciseMode.Hold
        ? Strings.F("session.of", Mathf.RoundToInt(_exercise.TargetHoldSeconds) + "s")
        : Strings.F("session.of", _exercise.TargetReps);
      _counter.Suffix = _exercise.Mode == ExerciseMode.Hold ? "s" : "";
      _counter.SetValue(0f, false);
      _ring.SetImmediate(0f);
      _ring.FillColor = t.good;
      _depthRing.SetImmediate(0f);
      Ui.SetActive(_depthRing, _exercise.Mode == ExerciseMode.Reps);
      _shownAngle = int.MinValue;
      _shownCount = int.MinValue;
      _shownBanner = null;
      _pill = Pill.None;
      _faultGlow = _lostGlow = false;
      _bannerText.text = "";
      Ui.SetActive(_banner, false);
    }

    private void RenderPhase()
    {
      var ready = _phase == Phase.GettingReady;
      var countdown = _phase == Phase.Countdown;
      var active = _phase == Phase.Active;
      var paused = _phase == Phase.Paused;
      var overlayState = _phase == Phase.Permission || _phase == Phase.Starting || _phase == Phase.Problem;

      _guide.gameObject.SetActive(ready || (countdown && !_resuming));
      _checklist.SetActive(ready);
      _countdown.gameObject.SetActive(countdown);
      _ringGroup.gameObject.SetActive(active || paused || (countdown && _resuming));
      _pauseButton.gameObject.SetActive(active);
      _voiceHint.gameObject.SetActive(active && UserSettings.VoiceCommands && App.Voice.IsListening);
      Ui.SetActive(_flipButton, ready);
      Ui.SetActive(_angleChip, active && UserSettings.ShowAngle);
      _statusPill.gameObject.SetActive(active || ready);
      _pausedPanel.SetActive(paused);
      _statePanel.SetActive(overlayState);
      _spinner.gameObject.SetActive(_phase == Phase.Starting);
      if (!active)
      {
        Ui.SetActive(_banner, false);
        _shownBanner = null;
        App.Glow.Release();
        _faultGlow = _lostGlow = false;
        _pill = Pill.None;
      }

      switch (_phase)
      {
        case Phase.Permission:
          RenderPermission(PermissionService.State(PermissionService.Camera));
          break;
        case Phase.Starting:
          _shownStage = -1;
          RenderStarting(App.Pipeline.Stage);
          break;
        case Phase.Problem:
          RenderProblem();
          break;
        case Phase.GettingReady:
          _checkMessage.text = Strings.T("ready.issue.NoPerson");
          SetPill(Pill.Position, Strings.T("ready.title"));
          break;
        case Phase.Countdown:
          _countdownCaption.text = Strings.T(_resuming ? "countdown.resume" : "countdown.get");
          RenderCountdownNumber(Mathf.CeilToInt(_countdownSeconds));
          break;
        case Phase.Paused:
          _pausedBody.text = PausedSummary();
          _pausedNote.text = _pausedByBackground ? Strings.T("session.pausedBackground")
            : UserSettings.VoiceCommands && App.Voice.IsListening ? Strings.T("session.voiceHint") : "";
          Ui.SetActive(_pausedNote, _pausedNote.text.Length > 0);
          break;
      }
    }

    private string PausedSummary()
    {
      if (_tracker == null)
      {
        return "";
      }
      var progress = _exercise.Mode == ExerciseMode.Hold
        ? Strings.F("result.hold", Mathf.FloorToInt(_tracker.HoldSeconds), Mathf.RoundToInt(_exercise.TargetHoldSeconds))
        : Strings.F("result.reps", _tracker.Reps, _exercise.TargetReps);
      return $"{progress} · {Format.Duration(_activeSeconds)}";
    }

    private void SetState(Icon icon, Color color, string title, string message)
    {
      _stateIcon.Icon = icon;
      _stateIcon.color = color;
      _stateBadge.color = Theme.WithAlpha(color, 0.16f);
      _stateTitle.text = title;
      _stateMessage.text = message;
      Ui.SetActive(_stateMessage, !string.IsNullOrEmpty(message));
      Ui.Clear(_stateButtons);
    }

    private void AddStateButton(string label, ButtonKind kind, System.Action onClick, Icon icon = Icon.None)
      => Ui.Button(_stateButtons, label, kind, onClick, icon, 56f);

    private void RenderPermission(PermissionState state)
    {
      var t = Theme.Current;
      if (state == PermissionState.DeniedForever)
      {
        SetState(Icon.Lock, t.warn, Strings.T("camera.permission.title"), Strings.T("camera.permission.forever"));
        AddStateButton(Strings.T("camera.permission.openSettings"), ButtonKind.Primary, PermissionService.OpenAppSettings, Icon.Settings);
        // Android also reports "denied for good" after an "Only this time" grant expires, or when it
        // auto-revokes an unused app's permission; the system dialog still works then.
        AddStateButton(Strings.T("camera.permission.allow"), ButtonKind.Secondary, RequestCamera, Icon.Camera);
      }
      else
      {
        SetState(Icon.Camera, t.primary, Strings.T("camera.permission.title"), Strings.T("camera.permission.body"));
        AddStateButton(Strings.T("camera.permission.allow"), ButtonKind.Primary, RequestCamera, Icon.Camera);
      }
      AddStateButton(Strings.T("common.back"), ButtonKind.Secondary, () => App.Nav.Back());
    }

    private void RenderStarting(StartupStage stage)
    {
      if ((int)stage == _shownStage)
      {
        return;
      }
      _shownStage = (int)stage;
      var t = Theme.Current;
      string message;
      switch (stage)
      {
        case StartupStage.LoadingModel:
          message = Strings.T("camera.loadingModel");
          break;
        case StartupStage.CheckingAr:
          message = Strings.T("camera.checkingAr");
          break;
        case StartupStage.InstallingAr:
          message = Strings.T("camera.installingAr");
          break;
        case StartupStage.NeedsPermission:
          Enter(Phase.Permission);
          return;
        default:
          message = Strings.T("camera.starting");
          break;
      }
      SetState(Icon.Camera, t.primary, _exercise.DisplayName, message);
      AddStateButton(Strings.T("common.cancel"), ButtonKind.Secondary, () => App.Nav.Back());
    }

    private void RenderProblem()
    {
      var t = Theme.Current;
      var pipeline = App.Pipeline;
      var other = pipeline.Facing == CameraFacing.Rear ? Strings.T("camera.useFront") : Strings.T("camera.useRear");
      switch (pipeline.Failure)
      {
        case PipelineFailure.ArUnsupported:
          SetState(Icon.Warning, t.warn, Strings.T("camera.unsupported.title"), Strings.T("camera.unsupported.body"));
          AddStateButton(Strings.T("camera.useFront"), ButtonKind.Primary, SwitchCamera, Icon.CameraFlip);
          break;
        case PipelineFailure.NoFrontCamera:
          SetState(Icon.Warning, t.warn, Strings.T("camera.failed.title"), Strings.T("camera.noFront"));
          AddStateButton(Strings.T("camera.useRear"), ButtonKind.Primary, SwitchCamera, Icon.CameraFlip);
          break;
        default:
          SetState(Icon.Error, t.bad, Strings.T("camera.failed.title"), pipeline.Facing == CameraFacing.Rear
            ? Strings.F("camera.timeout.rear", pipeline.FailureDetail ?? "?")
            : Strings.T("camera.timeout.front"));
          AddStateButton(Strings.T("common.retry"), ButtonKind.Primary, BeginCamera, Icon.Repeat);
          AddStateButton(other, ButtonKind.Secondary, SwitchCamera, Icon.CameraFlip);
          break;
      }
      AddStateButton(Strings.T("common.back"), ButtonKind.Ghost, () => App.Nav.Back());
    }

    /// <summary>Checklist rows follow FramingCheck's order (body, distance, angle): rows after the failing one are still unknown.</summary>
    private void RenderChecklist(FramingResult result, bool tooDark)
    {
      var issue = result.Issue;
      var bodyFail = issue == FramingIssue.NoPerson || issue == FramingIssue.NotFullyVisible || issue == FramingIssue.OutOfFrame
                     || issue == FramingIssue.NotInPosition;
      var distanceFail = issue == FramingIssue.TooClose || issue == FramingIssue.TooFar;
      var angleFail = issue == FramingIssue.TurnSideOn || issue == FramingIssue.FaceCamera;
      // 1 = ok, 0 = failing, -1 = not checked yet.
      SetRow(0, tooDark ? 0 : 1);
      SetRow(1, bodyFail ? 0 : 1);
      SetRow(2, bodyFail ? -1 : distanceFail ? 0 : 1);
      SetRow(3, bodyFail || distanceFail ? -1 : angleFail ? 0 : 1);

      var ok = result.Ok && !tooDark;
      var message = tooDark ? Strings.T("ready.issue.dark") : ok ? Strings.T("ready.hold") : Strings.T(IssueKeys[(int)issue]);
      if (_checkMessage.text != message)
      {
        _checkMessage.text = message;
      }
      var t = Theme.Current;
      var guideColor = ok ? t.good : t.warn;
      if (_guide.color != guideColor)
      {
        _guide.color = guideColor;
      }
      SetPill(ok ? Pill.Good : Pill.Position, ok ? Strings.T("ready.hold") : Strings.T("ready.title"));
    }

    private void SetRow(int index, int state)
    {
      var row = _rows[index];
      if (row.State == state)
      {
        return;
      }
      row.State = state;
      var t = Theme.Current;
      row.Icon.Icon = state == 1 ? Icon.CheckCircle : state == 0 ? Icon.Warning : Icon.Clock;
      row.Icon.color = state == 1 ? t.good : state == 0 ? t.warn : t.textMuted;
      row.Label.color = state == -1 ? t.textMuted : t.text;
    }

    private void RenderCountdownNumber(int number)
    {
      _countdownNumber.text = AngleNumber(number);
      UiAnimator.Pop(_countdownNumber.transform, 0.6f, 0.3f);
    }

    private void RenderActive(float now, bool lost, string activeCue, string banner)
    {
      var t = Theme.Current;

      // Counter and ring.
      if (_exercise.Mode == ExerciseMode.Hold)
      {
        var held = _tracker.HoldSeconds;
        var whole = Mathf.FloorToInt(held);
        if (whole != _shownCount)
        {
          _shownCount = whole;
          _counter.SetValue(whole);
        }
        _ring.Value = _exercise.TargetHoldSeconds > 0f ? held / _exercise.TargetHoldSeconds : 0f;
      }
      else
      {
        if (_tracker.Reps != _shownCount)
        {
          _shownCount = _tracker.Reps;
          _counter.SetValue(_tracker.Reps);
        }
        _ring.Value = _exercise.TargetReps > 0 ? _tracker.Reps / (float)_exercise.TargetReps : 0f;
        // Inner ring: how far into the movement the person is (rest → peak), a live depth gauge.
        var v = _tracker.PrimaryValue;
        _depthRing.Value = float.IsNaN(v) || lost ? 0f : Mathf.InverseLerp(_exercise.RestThreshold, _exercise.PeakThreshold, v);
      }

      // Angle chip, from a cached string table.
      if (UserSettings.ShowAngle)
      {
        var value = _tracker.PrimaryValue;
        var angle = float.IsNaN(value) || lost ? -1 : Mathf.Clamp(Mathf.RoundToInt(value), 0, 360);
        var isAngle = _exercise.Primary.Type == MetricType.Angle || _exercise.Primary.Type == MetricType.Inclination;
        if (!isAngle)
        {
          angle = -1;
        }
        if (angle != _shownAngle)
        {
          _shownAngle = angle;
          Ui.SetActive(_angleChip, angle >= 0);
          if (angle >= 0)
          {
            _angleText.text = AngleText[angle];
          }
        }
      }

      // Banner.
      if (!ReferenceEquals(banner, _shownBanner))
      {
        _shownBanner = banner;
        var show = !string.IsNullOrEmpty(banner);
        Ui.SetActive(_banner, show);
        if (show)
        {
          _bannerText.text = banner;
          // Amber for "where are you" guidance (out of view, not in position), red for form faults.
          var guidance = lost || (activeCue == null && ReferenceEquals(banner, _exercise.PositionHint));
          _banner.color = guidance ? Theme.WithAlpha(new Color(0.55f, 0.36f, 0f), 0.95f) : t.badStrong;
          UiAnimator.Pop(_banner.transform, 0.96f, 0.18f);
        }
      }

      // Edge glow: red while a fault is active, amber while out of view.
      var faultGlow = activeCue != null && !lost && _tracker.InPosition;
      if (faultGlow != _faultGlow || lost != _lostGlow)
      {
        _faultGlow = faultGlow;
        _lostGlow = lost;
        if (faultGlow)
        {
          App.Glow.Hold(t.bad);
        }
        else if (lost)
        {
          App.Glow.Hold(t.warn);
        }
        else
        {
          App.Glow.Release();
        }
      }
      _ring.FillColor = activeCue != null && !lost ? t.bad : t.good;

      // Status pill.
      if (now < _flashUntil)
      {
        SetPill(_flashGood ? Pill.FlashGood : Pill.FlashWarn, _flashMessage);
      }
      else if (lost)
      {
        SetPill(Pill.Lost, Strings.T("camera.tracking.lost"));
      }
      else if (!_tracker.InPosition)
      {
        SetPill(Pill.Position, Strings.T("session.position"));
      }
      else if (activeCue != null)
      {
        SetPill(Pill.Fix, Strings.T("session.fix"));
      }
      else
      {
        SetPill(Pill.Good, Strings.T("session.good"));
      }
    }

    private void SetPill(Pill pill, string text)
    {
      if (pill == _pill && ReferenceEquals(text, _statusText.text))
      {
        return;
      }
      var t = Theme.Current;
      if (pill != _pill)
      {
        _pill = pill;
        switch (pill)
        {
          case Pill.Good:
          case Pill.FlashGood:
            _statusIcon.Icon = Icon.CheckCircle;
            _statusPill.color = Theme.WithAlpha(new Color(0.05f, 0.35f, 0.18f), 0.92f);
            _statusIcon.color = t.good;
            break;
          case Pill.Fix:
            _statusIcon.Icon = Icon.Warning;
            _statusPill.color = Theme.WithAlpha(t.badStrong, 0.95f);
            _statusIcon.color = Color.white;
            break;
          case Pill.Lost:
          case Pill.FlashWarn:
            _statusIcon.Icon = Icon.Warning;
            _statusPill.color = Theme.WithAlpha(new Color(0.42f, 0.27f, 0f), 0.95f);
            _statusIcon.color = t.warn;
            break;
          default:
            _statusIcon.Icon = Icon.Person;
            _statusPill.color = Theme.WithAlpha(Color.black, 0.6f);
            _statusIcon.color = t.warn;
            break;
        }
      }
      if (_statusText.text != text)
      {
        _statusText.text = text;
      }
    }

    private void AnimateView(float now)
    {
      if (_phase == Phase.Starting && _spinner != null)
      {
        _spinner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 300f % 360f);
      }
    }

    private void OnClosePressed()
    {
      if (!HandleBack())
      {
        App.Nav.Back();
      }
    }

    private static string AngleNumber(int n) => n >= 0 && n < AngleText.Length ? AngleText[n].TrimEnd('°') : n.ToString(CultureInfo.InvariantCulture);

    private static string[] BuildIssueKeys()
    {
      var issues = (FramingIssue[])System.Enum.GetValues(typeof(FramingIssue));
      var keys = new string[issues.Length];
      foreach (var issue in issues)
      {
        keys[(int)issue] = "ready.issue." + issue;
      }
      return keys;
    }

    private static string[] BuildAngleText()
    {
      var values = new string[361];
      for (var i = 0; i < values.Length; i++)
      {
        values[i] = i.ToString(CultureInfo.InvariantCulture) + "°";
      }
      return values;
    }

    // Snapshot previews (Editor UI renders; no camera) ------------------------------------------

    /// <summary>Shows a representative state with sample values, for UiSnapshot.</summary>
    public void PreviewForSnapshot(string state)
    {
      _exercise = App.Selected;
      PrepareView();
      var t = Theme.Current;
      switch (state)
      {
        case "ready":
          Enter(Phase.GettingReady);
          SetRow(0, 1);
          SetRow(1, 1);
          SetRow(2, 0);
          SetRow(3, -1);
          _checkMessage.text = Strings.T("ready.issue.TooFar");
          _guide.color = t.warn;
          break;
        case "countdown":
          _resuming = false;
          Enter(Phase.Countdown);
          RenderCountdownNumber(2);
          break;
        case "active":
        case "fault":
          Enter(Phase.Active);
          _counter.SetValue(4, false);
          _ring.SetImmediate(0.4f);
          _depthRing.SetImmediate(0.7f);
          Ui.SetActive(_angleChip, true);
          _angleText.text = AngleText[96];
          if (state == "fault")
          {
            _bannerText.text = _exercise.FormRules.Count > 0 ? _exercise.FormRules[0].Cue : "Keep your chest up.";
            Ui.SetActive(_banner, true);
            _ring.FillColor = t.bad;
            SetPill(Pill.Fix, Strings.T("session.fix"));
          }
          else
          {
            SetPill(Pill.FlashGood, Strings.F("session.rep.good", 4));
          }
          break;
        case "paused":
          Enter(Phase.Paused);
          _counter.SetValue(6, false);
          _ring.SetImmediate(0.6f);
          _pausedBody.text = $"{Strings.F("result.reps", 6, _exercise.TargetReps)} · 1:12";
          break;
        case "permission":
          Enter(Phase.Permission);
          RenderPermission(PermissionState.NotAsked);
          break;
        case "unsupported":
          _phase = Phase.Problem;
          RenderPhase();
          SetState(Icon.Warning, t.warn, Strings.T("camera.unsupported.title"), Strings.T("camera.unsupported.body"));
          AddStateButton(Strings.T("camera.useFront"), ButtonKind.Primary, SwitchCamera, Icon.CameraFlip);
          AddStateButton(Strings.T("common.back"), ButtonKind.Ghost, () => App.Nav.Back());
          break;
        case "starting":
          _phase = Phase.Starting;
          RenderPhase();
          _shownStage = -1;
          RenderStarting(StartupStage.InstallingAr);
          break;
      }
    }
  }
}
