using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   "How to": an animated pictogram of the movement, goal/view/framing chips, instructions, key
  ///   cues, a camera-setup diagram (phone height and distance) and the camera choice, then Start.
  /// </summary>
  public class IntroScreen : ScreenBase
  {
    private TextMeshProUGUI _title;
    private StickFigureGraphic _figure;
    private RectTransform _chips;
    private TextMeshProUGUI _instructions;
    private RectTransform _cues;
    private TextMeshProUGUI _cameraHint;
    private TextMeshProUGUI _distance;
    private Image _rearChip;
    private Image _frontChip;

    public override ScreenId Id => ScreenId.Intro;

    protected override void Build()
    {
      var t = Theme.Current;
      ScreenChrome.TopBar(Root, "", () => App.Nav.Back(), out _title);
      var content = ScreenChrome.Body(Root, 92f);

      var hero = Ui.Box(content.transform, "Illustration", t.surface, t.radius);
      Ui.Size(hero, -1f, 220f);
      _figure = Ui.Rect(hero.transform, "Figure").gameObject.AddComponent<StickFigureGraphic>();
      Ui.Fill(_figure.rectTransform, 24f, 16f, 24f, 16f);
      _figure.color = t.text;
      _figure.Animated = true;

      _chips = (RectTransform)Ui.Flow(content.transform, "Chips", 8f).transform;

      ScreenChrome.Section(content.transform, Strings.T("intro.how"));
      _instructions = Ui.Label(content.transform, "", TextStyle.Body);

      ScreenChrome.Section(content.transform, Strings.T("intro.cues"));
      _cues = (RectTransform)Ui.VStack(content.transform, "Cues", 10f).transform;

      ScreenChrome.Section(content.transform, Strings.T("intro.camera"));
      var setup = Ui.Card(content.transform, "Camera Card", t.surface, 16f, 12f);
      var diagram = Ui.HStack(setup.transform, "Diagram", 8f, 0f, 0f, TextAnchor.MiddleCenter);
      diagram.childForceExpandWidth = false;
      Ui.IconView(diagram.transform, Icon.Phone, 40f, t.primary);
      var arrows = Ui.VStack(diagram.transform, "Distance", 0f);
      arrows.childAlignment = TextAnchor.MiddleCenter;
      Ui.Size(arrows, -1f, -1f, 1f);
      _distance = Ui.Label(arrows.transform, "", TextStyle.BodyStrong, t.text, TextAlignmentOptions.Center);
      Ui.IconView(arrows.transform, Icon.Distance, 32f, t.textMuted);
      Ui.IconView(diagram.transform, Icon.Person, 56f, t.text);
      _cameraHint = Ui.Label(setup.transform, "", TextStyle.Body, t.textMuted);

      var cameraRow = Ui.HStack(setup.transform, "Camera Choice", 8f);
      _rearChip = Ui.Chip(cameraRow.transform, Strings.T("intro.cameraRear"), Icon.Camera, null, null, () => SetCamera(CameraFacing.Rear));
      _frontChip = Ui.Chip(cameraRow.transform, Strings.T("intro.cameraFront"), Icon.CameraFlip, null, null, () => SetCamera(CameraFacing.Front));
      Ui.Label(setup.transform, Strings.T("intro.cameraNote"), TextStyle.Caption);

      var bottom = ScreenChrome.BottomBar(Root, 92f);
      var start = Ui.Button(bottom.transform, Strings.T("intro.start"), ButtonKind.Primary, () => App.StartSession(App.Selected), Icon.Play, 60f);
      Ui.Size(start, -1f, 60f, 1f);
    }

    public override void OnShow()
    {
      var e = App.Selected;
      if (e == null)
      {
        return;
      }
      var t = Theme.Current;
      _title.text = e.DisplayName;
      _figure.ExerciseId = e.Id;
      _figure.Animated = !UiAnimator.ReduceMotion;
      _figure.Phase = 0.5f;

      Ui.Clear(_chips);
      Ui.Chip(_chips, Format.Goal(e), e.Mode == ExerciseMode.Hold ? Icon.Clock : Icon.Repeat);
      Ui.Chip(_chips, Format.View(e), e.View == CameraView.Side ? Icon.SideView : Icon.FrontView);
      Ui.Chip(_chips, Format.Framing(e), Icon.Person);

      _instructions.text = e.Instructions;
      Ui.Clear(_cues);
      foreach (var cue in e.KeyCues)
      {
        var row = Ui.HStack(_cues, "Cue", 12f, 0f, 0f, TextAnchor.UpperLeft);
        Ui.IconView(row.transform, Icon.Check, 22f, t.good);
        var text = Ui.Label(row.transform, cue, TextStyle.Body);
        Ui.Size(text, -1f, -1f, 1f);
      }

      _distance.text = Strings.T(e.Framing == FramingMode.UpperBody ? "intro.distance.upper" : "intro.distance.full");
      _cameraHint.text = e.CameraHint;
      RefreshCameraChips();
    }

    private void SetCamera(CameraFacing facing)
    {
      UserSettings.Camera = facing;
      RefreshCameraChips();
    }

    private void RefreshCameraChips()
    {
      var front = UserSettings.Camera == CameraFacing.Front;
      Ui.SetChipSelected(_rearChip, !front);
      Ui.SetChipSelected(_frontChip, front);
    }
  }
}
