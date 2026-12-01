using System;
using RehabLens.Core;
using RehabLens.Feedback;
using RehabLens.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RehabLens.App
{
  /// <summary>
  ///   The app's composition root: creates the services (session history in SQLite, haptics, voice
  ///   commands, the rolling log), loads the exercise catalogue, builds every screen in code from
  ///   the UI kit and <see cref="Theme" />, and owns navigation and the Android back button.
  ///   Screens: Onboarding (first run) → Home → Intro → Session → Summary, plus History, History
  ///   detail, Settings and About. The scene only provides the references below (wired by
  ///   RehabLens.EditorTools.ArPoseSceneBuilder).
  /// </summary>
  public class RehabAppController : MonoBehaviour
  {
    [Header("Tracking")]
    [SerializeField] private ExercisePipeline _pipeline;
    [SerializeField] private ExerciseCatalog _catalog;
    [SerializeField] private SkeletonFeedbackGraphic _overlay;
    [SerializeField] private CueSpeaker _speaker;
    [SerializeField] private FeedbackAudio _audio;
    [SerializeField] private DebugOverlay _debug;

    [Header("UI")]
    [SerializeField] private Theme _theme;
    [Tooltip("Full-screen RectTransform under the main canvas; the app UI is built inside it.")]
    [SerializeField] private RectTransform _uiRoot;

    [Tooltip("Second back press within this time on Home leaves the app.")]
    [SerializeField] private float _exitBackSeconds = 2f;

    private AppContext _app;
    private float _lastRootBackAt = float.NegativeInfinity;

    public AppContext Context => _app;

    private void Awake()
    {
      UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
      // Portrait only: the preview, overlay mapping and framing checks are laid out for it, and a
      // mid-session rotation would leave the MediaPipe Screen rotated for the old orientation.
      UnityEngine.Screen.orientation = ScreenOrientation.Portrait;
      Application.targetFrameRate = 30;
      AppLog.Start();
      Initialize(Application.persistentDataPath);
    }

    /// <summary>Builds services and screens once. Also called by the Editor snapshot tool (with a temp data folder).</summary>
    public AppContext Initialize(string dataDirectory)
    {
      if (_app != null)
      {
        return _app;
      }
      Theme.Current = _theme;
      ApplySettings();

      if (GetComponent<MainThread>() == null)
      {
        gameObject.AddComponent<MainThread>();
      }
      var voice = GetComponent<VoiceCommands>();
      if (voice == null)
      {
        voice = gameObject.AddComponent<VoiceCommands>();
      }
      _app = new AppContext
      {
        History = new HistoryService(),
        Haptics = new HapticsService(),
        Audio = _audio,
        Speaker = _speaker,
        Pipeline = _pipeline,
        Overlay = _overlay,
        Debug = _debug,
        Voice = voice,
      };
      _app.History.Open(dataDirectory);
      _app.Exercises = _catalog != null ? _catalog.LoadAll(_app.LoadErrors) : _app.Exercises;
      if (_catalog == null)
      {
        _app.LoadErrors.Add("No exercise catalogue assigned.");
      }

      BuildUi();
      UserSettings.Changed += ApplySettings;
      return _app;
    }

    private void BuildUi()
    {
      var t = Theme.Current;
      var background = Ui.Box(_uiRoot, "App Background", t.background);
      Ui.Fill(background.rectTransform);
      _app.Glow = Ui.Rect(_uiRoot, "Edge Glow").gameObject.AddComponent<EdgeGlow>();
      Ui.Fill(_app.Glow.rectTransform);

      var safe = Ui.Fill(Ui.Rect(_uiRoot, "Safe Area"));
      safe.gameObject.AddComponent<SafeArea>();
      var screens = Ui.Fill(Ui.Rect(safe, "Screens"));
      var safeOverlay = Ui.Fill(Ui.Rect(safe, "Overlay"));
      var fullOverlay = Ui.Fill(Ui.Rect(_uiRoot, "Modal"));

      _app.Nav = new Navigator(background.gameObject);
      _app.Snackbar = Snackbar.Create(safeOverlay);
      _app.Dialog = Dialog.Create(fullOverlay);
      // A dialog belongs to the screen that opened it; leaving that screen (e.g. a voice "stop"
      // while "End this session?" is open) must not leave it answerable over the next screen.
      _app.Nav.Changed += _ => _app.Dialog.Dismiss();

      Add<OnboardingScreen>(screens);
      Add<HomeScreen>(screens);
      Add<IntroScreen>(screens);
      Add<SessionScreen>(screens);
      Add<SummaryScreen>(screens);
      Add<HistoryScreen>(screens);
      Add<HistoryDetailScreen>(screens);
      Add<SettingsScreen>(screens);
      Add<AboutScreen>(screens);
    }

    private void Add<T>(RectTransform parent) where T : ScreenBase
    {
      var rt = Ui.Fill(Ui.Rect(parent, typeof(T).Name));
      rt.gameObject.AddComponent<CanvasGroup>();
      var screen = rt.gameObject.AddComponent<T>();
      screen.Init(_app);
      _app.Nav.Register(screen);
    }

    private void Start()
    {
      // Unity's default 10 px drag threshold is under 1.5 mm on a high-density phone, so a slightly
      // wobbly tap on a card inside a scroll list turns into a scroll and the tap is lost.
      var events = EventSystem.current;
      if (events != null)
      {
        var dpi = UnityEngine.Screen.dpi > 0f ? UnityEngine.Screen.dpi : 160f;
        events.pixelDragThreshold = Mathf.Max(events.pixelDragThreshold, Mathf.RoundToInt(dpi * 0.08f));
      }
      _app.Nav.Reset(UserSettings.OnboardingDone ? ScreenId.Home : ScreenId.Onboarding);
      if (_app.History.RecoveredFromCorruption)
      {
        _app.Toast(Strings.T("storage.recovered"));
      }
      else if (_app.History.ImportedLegacySessions > 0)
      {
        _app.Toast(Strings.F("storage.imported", _app.History.ImportedLegacySessions));
      }
    }

    private void OnDestroy()
    {
      UserSettings.Changed -= ApplySettings;
      _app?.History.Dispose();
      _app?.Haptics.Dispose();
    }

    private void ApplySettings()
    {
      var theme = Theme.Current;
      ScaledText.Scale = UserSettings.LargeText ? theme.largeTextScale : 1f;
      UiAnimator.ReduceMotion = UserSettings.ReduceMotion;
      if (_speaker != null)
      {
        _speaker.Volume = UserSettings.EffectiveVoice;
      }
    }

    private void Update()
    {
      // Android's back button arrives as Escape.
      var keyboard = Keyboard.current;
      if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
      {
        return;
      }
      if (_app.Dialog.IsOpen)
      {
        _app.Dialog.Cancel();
        return;
      }
      if (_app.Nav.Back())
      {
        return;
      }
      // At the root: a second press within the window leaves the app (to the background, like Android apps).
      var now = Time.unscaledTime;
      if (now - _lastRootBackAt < _exitBackSeconds)
      {
        MoveToBackground();
        return;
      }
      _lastRootBackAt = now;
      _app.Toast(Strings.T("back.exit"));
    }

    private static void MoveToBackground()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      try
      {
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        activity.Call<bool>("moveTaskToBack", true);
      }
      catch (Exception e)
      {
        Debug.LogWarning("[RehabAppController] moveTaskToBack failed: " + e.Message);
        Application.Quit();
      }
#else
      Application.Quit();
#endif
    }
  }
}
