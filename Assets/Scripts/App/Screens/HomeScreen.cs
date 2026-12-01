using System;
using System.Collections.Generic;
using System.Linq;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   Home: greeting, this week's sessions and streak, any storage/config problem, and one card per
  ///   exercise (pictogram, goal and camera-view chips, last result and personal best).
  /// </summary>
  public class HomeScreen : ScreenBase
  {
    private sealed class Card
    {
      public ExerciseDefinition Exercise;
      public TextMeshProUGUI Last;
    }

    private readonly List<Card> _cards = new List<Card>();
    private TextMeshProUGUI _greeting;
    private TextMeshProUGUI _week;
    private TextMeshProUGUI _streak;
    private Image _streakChip;
    private Image _problemCard;
    private TextMeshProUGUI _problemText;

    public override ScreenId Id => ScreenId.Home;

    protected override void Build()
    {
      var t = Theme.Current;
      Ui.Scroll(Root, "Scroll", out var content, 12f, 16f, 16f);
      content.padding.bottom = Mathf.RoundToInt(t.Dp(32f));

      // Header: greeting + title, History and Settings.
      var header = Ui.HStack(content.transform, "Header", 4f, 0f, 0f, TextAnchor.MiddleLeft);
      var titles = Ui.VStack(header.transform, "Titles", 0f);
      Ui.Size(titles, -1f, -1f, 1f);
      _greeting = Ui.Label(titles.transform, "", TextStyle.Body, t.textMuted);
      Ui.Label(titles.transform, Strings.T("app.name"), TextStyle.Display);
      Ui.IconButton(header.transform, Icon.History, Strings.T("home.history"), () => App.Nav.Show(ScreenId.History), t.surface);
      Ui.IconButton(header.transform, Icon.Settings, Strings.T("common.settings"), () => App.Nav.Show(ScreenId.Settings), t.surface);
      Ui.Label(content.transform, Strings.T("home.subtitle"), TextStyle.Body, t.textMuted);

      // This week.
      var week = Ui.Card(content.transform, "Week Card", t.surface, 16f, 6f);
      Ui.Label(week.transform, Strings.T("home.week"), TextStyle.Overline);
      // Wraps the streak chip under the totals when both don't fit (larger text, narrow phones).
      var weekRow = Ui.Flow(week.transform, "Row", 12f);
      _week = Ui.Label(weekRow.transform, "", TextStyle.Heading);
      _week.textWrappingMode = TextWrappingModes.NoWrap;
      _streakChip = Ui.Chip(weekRow.transform, "", Icon.Flame, Theme.WithAlpha(t.warn, 0.18f), t.warn);
      _streak = _streakChip.GetComponentInChildren<TextMeshProUGUI>();

      // Problems (storage unavailable, configs that failed to load).
      var problem = Ui.Card(content.transform, "Problem Card", Theme.WithAlpha(t.warn, 0.14f), 16f, 8f);
      _problemCard = problem.GetComponent<Image>();
      var problemRow = Ui.HStack(problem.transform, "Row", 12f, 0f, 0f, TextAnchor.UpperLeft);
      Ui.IconView(problemRow.transform, Icon.Warning, 24f, t.warn);
      _problemText = Ui.Label(problemRow.transform, "", TextStyle.Body);
      Ui.Size(_problemText, -1f, -1f, 1f);

      ScreenChrome.Section(content.transform, Strings.T("home.exercises"));
      foreach (var exercise in App.Exercises)
      {
        _cards.Add(BuildCard(content.transform, exercise));
      }
    }

    private Card BuildCard(Transform parent, ExerciseDefinition e)
    {
      var t = Theme.Current;
      var surface = Ui.Box(parent, "Exercise " + e.Id, t.surface, t.radius);
      Ui.Tappable(surface, () => App.OpenExercise(e));
      var row = surface.gameObject.AddComponent<HorizontalLayoutGroup>();
      row.padding = Ui.Pad(14f, 14f);
      row.spacing = t.Dp(14f);
      row.childAlignment = TextAnchor.MiddleLeft;
      row.childControlWidth = true;
      row.childControlHeight = true;
      row.childForceExpandWidth = false;
      row.childForceExpandHeight = false;

      var tile = Ui.Box(surface.transform, "Pictogram", t.surfaceRaised, t.radiusSmall);
      Ui.Size(tile, 76f, 76f);
      var figure = Ui.Rect(tile.transform, "Figure").gameObject.AddComponent<StickFigureGraphic>();
      Ui.Fill(figure.rectTransform, 8f, 8f, 8f, 8f);
      figure.ExerciseId = e.Id;
      figure.Phase = e.Mode == ExerciseMode.Hold ? 0f : 0.55f;
      figure.color = t.text;

      var texts = Ui.VStack(surface.transform, "Texts", 6f);
      Ui.Size(texts, -1f, -1f, 1f);
      var name = Ui.Label(texts.transform, e.DisplayName, TextStyle.Heading);
      name.textWrappingMode = TextWrappingModes.NoWrap;
      name.overflowMode = TextOverflowModes.Ellipsis;
      var chips = Ui.Flow(texts.transform, "Chips", 6f);
      Ui.Chip(chips.transform, Format.Goal(e), e.Mode == ExerciseMode.Hold ? Icon.Clock : Icon.Repeat);
      Ui.Chip(chips.transform, Format.View(e), e.View == CameraView.Side ? Icon.SideView : Icon.FrontView);
      var last = Ui.Label(texts.transform, "", TextStyle.Caption);

      Ui.IconView(surface.transform, Icon.ChevronRight, 24f, t.textMuted);
      return new Card { Exercise = e, Last = last };
    }

    public override void OnShow()
    {
      var t = Theme.Current;
      var now = DateTime.Now;
      _greeting.text = Format.Greeting(now);
      var sessions = App.History.Sessions;

      var week = HistoryStats.ThisWeek(sessions, now).ToList();
      if (week.Count == 0)
      {
        _week.text = Strings.T("home.week.none");
      }
      else
      {
        var count = week.Count == 1 ? Strings.T("home.week.session1") : Strings.F("home.week.sessions", week.Count);
        _week.text = $"{count} · {Strings.F("home.week.reps", week.Sum(s => s.completedReps))}";
      }
      var streak = HistoryStats.StreakDays(sessions, now);
      _streak.text = streak > 0 ? Strings.F("home.streak", streak) : Strings.T("home.streak.none");
      _streakChip.color = Theme.WithAlpha(streak > 0 ? t.warn : t.textMuted, 0.18f);
      foreach (var g in _streakChip.GetComponentsInChildren<Graphic>())
      {
        if (g != _streakChip)
        {
          g.color = streak > 0 ? t.warn : t.textMuted;
        }
      }

      var problems = new List<string>();
      if (!App.History.IsAvailable && !string.IsNullOrEmpty(App.History.Error))
      {
        problems.Add(App.History.Error);
      }
      if (App.LoadErrors.Count > 0)
      {
        problems.Add(Strings.T("home.loadErrors") + "\n" + string.Join("\n", App.LoadErrors));
      }
      Ui.SetActive(_problemCard, problems.Count > 0);
      _problemText.text = string.Join("\n\n", problems);

      foreach (var card in _cards)
      {
        var lastSession = HistoryStats.Last(sessions, card.Exercise.Id);
        if (lastSession == null)
        {
          card.Last.text = Strings.T("home.never");
          continue;
        }
        var line = Strings.F("home.last", Format.Result(lastSession), Format.RelativeDay(lastSession.StartLocal, now));
        var best = HistoryStats.Best(sessions, card.Exercise.Id);
        if (best != null)
        {
          line += "  ·  " + Strings.F("home.best", Format.Score(best));
        }
        card.Last.text = line;
      }
    }
  }
}
