using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   First-run introduction, three pages: set up the phone, live feedback, progress (with the
  ///   privacy note). Swipe or Next; Skip any time. Shown again from Settings.
  /// </summary>
  public class OnboardingScreen : ScreenBase, IBeginDragHandler, IEndDragHandler, IDragHandler
  {
    private const int Pages = 3;
    private int _page;
    private RectTransform _illustration;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _body;
    private TextMeshProUGUI _privacy;
    private readonly Image[] _dots = new Image[Pages];
    private Button _next;
    private Button _skip;
    private Vector2 _dragStart;

    public override ScreenId Id => ScreenId.Onboarding;

    protected override void Build()
    {
      var t = Theme.Current;
      // A full-size transparent graphic so swipes anywhere reach the drag handlers.
      var hit = gameObject.AddComponent<Image>();
      hit.color = Color.clear;

      _skip = Ui.Button(Root, Strings.T("common.skip"), ButtonKind.Ghost, Finish, Icon.None, 48f);
      Ui.Place((RectTransform)_skip.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(110f, 48f));

      var column = Ui.VStack(Root, "Column", 20f, 28f, 0f);
      column.childAlignment = TextAnchor.MiddleCenter;
      Ui.Fill((RectTransform)column.transform, 0f, 120f, 0f, 64f);
      Ui.Spacer(column.transform, 0f, true);
      var art = Ui.Box(column.transform, "Illustration", t.surface, 28f);
      Ui.Size(art, -1f, 280f);
      _illustration = art.rectTransform;
      _title = Ui.Label(column.transform, "", TextStyle.Display, t.text, TextAlignmentOptions.Center);
      _body = Ui.Label(column.transform, "", TextStyle.Body, t.textMuted, TextAlignmentOptions.Center);
      _privacy = Ui.Label(column.transform, Strings.T("onboarding.privacy"), TextStyle.Caption, t.good, TextAlignmentOptions.Center);
      var dots = Ui.HStack(column.transform, "Dots", 10f, 0f, 0f, TextAnchor.MiddleCenter);
      for (var i = 0; i < Pages; i++)
      {
        _dots[i] = Ui.Circle(dots.transform, "Dot", t.surfaceRaised, 10f);
      }
      Ui.Spacer(column.transform, 0f, true);

      var bottom = ScreenChrome.BottomBar(Root, 100f);
      _next = Ui.Button(bottom.transform, Strings.T("common.next"), ButtonKind.Primary, Next, Icon.ChevronRight, 60f);
      Ui.Size(_next, -1f, 60f, 1f);
    }

    public override void OnShow()
    {
      _page = 0;
      Render();
    }

    private void Render()
    {
      var t = Theme.Current;
      _title.text = Strings.T($"onboarding.{_page + 1}.title");
      _body.text = Strings.T($"onboarding.{_page + 1}.body");
      Ui.SetActive(_privacy, _page == Pages - 1);
      for (var i = 0; i < Pages; i++)
      {
        _dots[i].color = i == _page ? t.primary : t.surfaceRaised;
        _dots[i].rectTransform.localScale = Vector3.one * (i == _page ? 1.3f : 1f);
      }
      Ui.SetButtonLabel(_next, Strings.T(_page == Pages - 1 ? "onboarding.start" : "common.next"));
      Ui.SetActive(_skip, _page < Pages - 1);

      Ui.Clear(_illustration);
      switch (_page)
      {
        case 0:
        {
          var row = Ui.HStack(_illustration, "Setup", 20f, 24f, 0f, TextAnchor.MiddleCenter);
          Ui.Fill((RectTransform)row.transform);
          Ui.IconView(row.transform, Icon.Phone, 72f, t.primary);
          var middle = Ui.VStack(row.transform, "Distance", 4f);
          middle.childAlignment = TextAnchor.MiddleCenter;
          Ui.Label(middle.transform, Strings.T("intro.distance.full"), TextStyle.Heading, t.text, TextAlignmentOptions.Center);
          Ui.IconView(middle.transform, Icon.Distance, 48f, t.textMuted);
          Figure(row.transform, "squat", 0f, 120f);
          break;
        }
        case 1:
        {
          var row = Ui.HStack(_illustration, "Feedback", 16f, 24f, 0f, TextAnchor.MiddleCenter);
          Ui.Fill((RectTransform)row.transform);
          var good = Figure(row.transform, "squat", 1f, 150f);
          good.color = t.good;
          var badges = Ui.VStack(row.transform, "Badges", 10f);
          Ui.Chip(badges.transform, Strings.T("session.good"), Icon.CheckCircle, Theme.WithAlpha(t.good, 0.2f), t.good);
          Ui.Chip(badges.transform, Strings.T("session.fix"), Icon.Warning, Theme.WithAlpha(t.bad, 0.2f), t.bad);
          Ui.Chip(badges.transform, Strings.F("session.rep.good", 4), Icon.Volume, Theme.WithAlpha(t.primary, 0.2f), t.primary);
          break;
        }
        default:
        {
          var plot = Ui.Rect(_illustration, "Trend");
          Ui.Fill(plot, 28f, 36f, 28f, 36f);
          var line = plot.gameObject.AddComponent<LineChartGraphic>();
          line.SetValues(new[] { 48f, 55f, 62f, 60f, 71f, 78f, 86f });
          break;
        }
      }
    }

    private static StickFigureGraphic Figure(Transform parent, string id, float phase, float sizeDp)
    {
      var figure = Ui.Rect(parent, "Figure").gameObject.AddComponent<StickFigureGraphic>();
      figure.ExerciseId = id;
      figure.Phase = phase;
      figure.color = Theme.Current.text;
      Ui.Size(figure, sizeDp, sizeDp);
      return figure;
    }

    private void Next()
    {
      if (_page < Pages - 1)
      {
        _page++;
        Render();
      }
      else
      {
        Finish();
      }
    }

    private void Previous()
    {
      if (_page > 0)
      {
        _page--;
        Render();
      }
    }

    private void Finish()
    {
      UserSettings.OnboardingDone = true;
      if (App.Nav.Depth > 1)
      {
        App.Nav.Back();
      }
      else
      {
        App.Nav.Reset(ScreenId.Home);
      }
    }

    public override bool HandleBack()
    {
      if (_page > 0)
      {
        Previous();
        return true;
      }
      return false;
    }

    public void OnBeginDrag(PointerEventData eventData) => _dragStart = eventData.position;

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
      var dx = eventData.position.x - _dragStart.x;
      if (Mathf.Abs(dx) < UnityEngine.Screen.width * 0.15f)
      {
        return;
      }
      if (dx < 0f)
      {
        Next();
      }
      else
      {
        Previous();
      }
    }

    /// <summary>Shows page <paramref name="page" /> (snapshots).</summary>
    public void PreviewPage(int page)
    {
      _page = Mathf.Clamp(page, 0, Pages - 1);
      Render();
    }
  }
}
