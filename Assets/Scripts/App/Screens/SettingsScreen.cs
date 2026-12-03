using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   Settings grouped as Sound, Voice, Feedback, Camera, Accessibility and Data, plus About.
  ///   Every control writes through <see cref="UserSettings" /> at once (no Save button); the
  ///   microphone is requested only when voice commands are turned on.
  /// </summary>
  public class SettingsScreen : ScreenBase
  {
    private SwitchControl _sound;
    private Slider _sfx;
    private SwitchControl _counts;
    private SwitchControl _cues;
    private Slider _voice;
    private SwitchControl _vibrate;
    private SwitchControl _angle;
    private Image _rearChip;
    private Image _frontChip;
    private SwitchControl _largeText;
    private SwitchControl _reduceMotion;
    private SwitchControl _voiceCommands;
    private TextMeshProUGUI _voiceStatus;

    public override ScreenId Id => ScreenId.Settings;

    protected override void Build()
    {
      ScreenChrome.TopBar(Root, Strings.T("settings.title"), () => App.Nav.Back(), out _);
      var content = ScreenChrome.Body(Root, 0f, 12f);

      var sound = Group(content.transform, "settings.sound");
      _sound = Ui.SwitchRow(sound, Icon.Volume, Strings.T("settings.sound.effects"), Strings.T("settings.sound.effects.desc"), !UserSettings.Muted,
        on => UserSettings.Muted = !on);
      SliderRow(sound, "settings.sound.volume", UserSettings.SfxVolume, v => UserSettings.SfxVolume = v, out _sfx);

      var voice = Group(content.transform, "settings.voice");
      _counts = Ui.SwitchRow(voice, Icon.Repeat, Strings.T("settings.voice.counts"), null, UserSettings.SpeakCounts, on => UserSettings.SpeakCounts = on);
      _cues = Ui.SwitchRow(voice, Icon.Info, Strings.T("settings.voice.cues"), null, UserSettings.SpeakCues, on => UserSettings.SpeakCues = on);
      SliderRow(voice, "settings.voice.volume", UserSettings.VoiceVolume, v => UserSettings.VoiceVolume = v, out _voice);

      var feedback = Group(content.transform, "settings.feedback");
      _vibrate = Ui.SwitchRow(feedback, Icon.Vibrate, Strings.T("settings.vibrate"), Strings.T("settings.vibrate.desc"), UserSettings.Vibrate,
        on => UserSettings.Vibrate = on);
      _angle = Ui.SwitchRow(feedback, Icon.Target, Strings.T("settings.angle"), Strings.T("settings.angle.desc"), UserSettings.ShowAngle,
        on => UserSettings.ShowAngle = on);

      var camera = Group(content.transform, "settings.camera");
      Ui.Label(camera, Strings.T("settings.camera.default"), TextStyle.Body);
      var cameraRow = Ui.HStack(camera, "Camera Choice", 8f);
      _rearChip = Ui.Chip(cameraRow.transform, Strings.T("intro.cameraRear"), Icon.Camera, null, null, () => SetCamera(CameraFacing.Rear));
      _frontChip = Ui.Chip(cameraRow.transform, Strings.T("intro.cameraFront"), Icon.CameraFlip, null, null, () => SetCamera(CameraFacing.Front));
      Ui.Label(camera, Strings.T("intro.cameraNote"), TextStyle.Caption);

      var access = Group(content.transform, "settings.access");
      _largeText = Ui.SwitchRow(access, Icon.TextSize, Strings.T("settings.largeText"), null, UserSettings.LargeText, on => UserSettings.LargeText = on);
      _reduceMotion = Ui.SwitchRow(access, Icon.Sun, Strings.T("settings.reduceMotion"), Strings.T("settings.reduceMotion.desc"), UserSettings.ReduceMotion,
        on => UserSettings.ReduceMotion = on);
      _voiceCommands = Ui.SwitchRow(access, Icon.Mic, Strings.T("settings.voiceCommands"), Strings.T("settings.voiceCommands.desc"),
        UserSettings.VoiceCommands, OnVoiceCommandsChanged);
      _voiceStatus = Ui.Label(access, "", TextStyle.Caption, Theme.Current.warn);

      var data = Group(content.transform, "settings.data");
      Ui.Button(data, Strings.T("settings.export"), ButtonKind.Secondary, () => App.Toast(App.History.ExportCsv(App.History.Sessions)), Icon.Share);
      Ui.Button(data, Strings.T("settings.tutorial"), ButtonKind.Secondary, () => App.Nav.Show(ScreenId.Onboarding), Icon.Help);
      Ui.Button(data, Strings.T("settings.clear"), ButtonKind.Danger, ConfirmClear, Icon.Trash);

      var about = Ui.Box(content.transform, "About Row", Theme.Current.surface, Theme.Current.radius);
      Ui.Tappable(about, () => App.Nav.Show(ScreenId.About));
      var aboutRow = about.gameObject.AddComponent<HorizontalLayoutGroup>();
      aboutRow.padding = Ui.Pad(16f, 16f);
      aboutRow.spacing = Theme.Current.Dp(12f);
      aboutRow.childAlignment = TextAnchor.MiddleLeft;
      aboutRow.childControlWidth = true;
      aboutRow.childControlHeight = true;
      aboutRow.childForceExpandWidth = false;
      Ui.IconView(about.transform, Icon.Info, 24f, Theme.Current.textMuted);
      var aboutText = Ui.Label(about.transform, Strings.T("settings.about"), TextStyle.Body);
      Ui.Size(aboutText, -1f, -1f, 1f);
      Ui.IconView(about.transform, Icon.ChevronRight, 24f, Theme.Current.textMuted);
    }

    private static Transform Group(Transform parent, string titleKey)
    {
      ScreenChrome.Section(parent, Strings.T(titleKey));
      return Ui.Card(parent, "Group " + titleKey, Theme.Current.surface, 16f, 4f).transform;
    }

    private static void SliderRow(Transform parent, string labelKey, float value, System.Action<float> changed, out Slider slider)
    {
      Ui.Label(parent, Strings.T(labelKey), TextStyle.Caption);
      slider = Ui.Slider(parent, labelKey, value, changed);
    }

    public override void OnShow()
    {
      _sound.IsOn = !UserSettings.Muted;
      _sfx.SetValueWithoutNotify(UserSettings.SfxVolume);
      _counts.IsOn = UserSettings.SpeakCounts;
      _cues.IsOn = UserSettings.SpeakCues;
      _voice.SetValueWithoutNotify(UserSettings.VoiceVolume);
      _vibrate.IsOn = UserSettings.Vibrate;
      _angle.IsOn = UserSettings.ShowAngle;
      _largeText.IsOn = UserSettings.LargeText;
      _reduceMotion.IsOn = UserSettings.ReduceMotion;
      _voiceCommands.IsOn = UserSettings.VoiceCommands && PermissionService.Has(PermissionService.Microphone);
      Ui.SetActive(_voiceStatus, false);
      RefreshCamera();
    }

    private void SetCamera(CameraFacing facing)
    {
      UserSettings.Camera = facing;
      RefreshCamera();
    }

    private void RefreshCamera()
    {
      var front = UserSettings.Camera == CameraFacing.Front;
      Ui.SetChipSelected(_rearChip, !front);
      Ui.SetChipSelected(_frontChip, front);
    }

    private void OnVoiceCommandsChanged(bool on)
    {
      if (!on)
      {
        UserSettings.VoiceCommands = false;
        Ui.SetActive(_voiceStatus, false);
        return;
      }
      // Ask for the microphone only now, when the user opts in.
      PermissionService.Request(PermissionService.Microphone, state =>
      {
        var granted = state == PermissionState.Granted;
        UserSettings.VoiceCommands = granted;
        _voiceCommands.IsOn = granted;
        _voiceStatus.text = granted ? "" : Strings.T("voice.noMic");
        Ui.SetActive(_voiceStatus, !granted);
        if (!granted && state == PermissionState.DeniedForever)
        {
          PermissionService.OpenAppSettings();
        }
      });
    }

    private void ConfirmClear()
    {
      App.Dialog.Show(Strings.T("history.clear.title"), Strings.T("history.clear.body"), Strings.T("history.clear.ok"), ButtonKind.Danger, () =>
      {
        if (App.History.Clear())
        {
          App.Toast(Strings.T("history.cleared"));
        }
      });
    }
  }
}
