using System.Linq;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   After a set: result headline (with a personal-best badge and confetti when earned), stat
  ///   tiles, form per rep (tap a bar for that rep), what to work on, whether it was saved; then
  ///   Do again or Done.
  /// </summary>
  public class SummaryScreen : ScreenBase
  {
    private Image _badge;
    private IconGraphic _badgeIcon;
    private TextMeshProUGUI _headline;
    private TextMeshProUGUI _exerciseName;
    private Image _pbChip;
    private RectTransform _tiles;
    private TextMeshProUGUI _partial;
    private RepChartView _repChart;
    private RectTransform _faults;
    private IconGraphic _savedIcon;
    private TextMeshProUGUI _saved;
    private ConfettiGraphic _confetti;

    public override ScreenId Id => ScreenId.Summary;

    protected override void Build()
    {
      var t = Theme.Current;
      var close = Ui.IconButton(Root, Icon.Close, Strings.T("common.close"), Done);
      Ui.Place((RectTransform)close.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -8f), new Vector2(48f, 48f));
      var content = ScreenChrome.Body(Root, 92f);

      var hero = Ui.VStack(content.transform, "Hero", 8f, 0f, 8f);
      hero.childAlignment = TextAnchor.UpperCenter;
      hero.childForceExpandWidth = false;
      _badge = Ui.Circle(hero.transform, "Badge", Theme.WithAlpha(t.good, 0.16f), 96f);
      _badgeIcon = Ui.IconView(_badge.transform, Icon.Trophy, 52f, t.good);
      Ui.Place(_badgeIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
      _headline = Ui.Label(hero.transform, "", TextStyle.Display, t.text, TextAlignmentOptions.Center);
      _exerciseName = Ui.Label(hero.transform, "", TextStyle.Body, t.textMuted, TextAlignmentOptions.Center);
      _pbChip = Ui.Chip(hero.transform, Strings.T("summary.pb"), Icon.Trophy, Theme.WithAlpha(t.warn, 0.2f), t.warn);

      _tiles = (RectTransform)Ui.VStack(content.transform, "Tiles", 12f).transform;
      _partial = Ui.Label(content.transform, "", TextStyle.Caption);
      _repChart = RepChartView.Create(content.transform, Strings.T("summary.chart"));

      ScreenChrome.Section(content.transform, Strings.T("summary.work"));
      _faults = (RectTransform)Ui.Card(content.transform, "Faults", t.surface, 16f, 12f).transform;

      var savedRow = Ui.HStack(content.transform, "Saved", 8f, 4f, 0f, TextAnchor.MiddleLeft);
      _savedIcon = Ui.IconView(savedRow.transform, Icon.CheckCircle, 20f, t.good);
      _saved = Ui.Label(savedRow.transform, "", TextStyle.Caption);

      var bottom = ScreenChrome.BottomBar(Root, 92f);
      Ui.Size(Ui.Button(bottom.transform, Strings.T("summary.again"), ButtonKind.Secondary, DoAgain, Icon.Repeat, 60f), -1f, 60f, 1f);
      Ui.Size(Ui.Button(bottom.transform, Strings.T("common.done"), ButtonKind.Primary, Done, Icon.Check, 60f), -1f, 60f, 1f);

      _confetti = Ui.Rect(Root, "Confetti").gameObject.AddComponent<ConfettiGraphic>();
      Ui.Fill(_confetti.rectTransform);
    }

    public override void OnShow()
    {
      var r = App.LastSession;
      if (r == null)
      {
        return;
      }
      var t = Theme.Current;
      var pb = App.LastSessionSaved && HistoryStats.IsPersonalBest(App.History.Sessions, r);
      var good = r.IsCompleted;
      _headline.text = Strings.T(good ? "summary.complete" : "summary.stopped");
      _exerciseName.text = $"{r.exerciseName} · {Format.When(r.StartLocal)}";
      _badgeIcon.Icon = good ? Icon.Trophy : Icon.Info;
      var accent = good ? t.good : t.warn;
      _badgeIcon.color = accent;
      _badge.color = Theme.WithAlpha(accent, 0.16f);
      Ui.SetActive(_pbChip, pb);

      Ui.Clear(_tiles);
      var row1 = Ui.HStack(_tiles, "Row", 12f);
      row1.childForceExpandWidth = true;
      var row2 = Ui.HStack(_tiles, "Row", 12f);
      row2.childForceExpandWidth = true;
      var form = Format.Percent(r.formPercent);
      if (r.IsHold)
      {
        Ui.StatTile(row1.transform, Strings.T("summary.held"), Format.Result(r), t.text, Icon.Clock);
        Ui.StatTile(row1.transform, Strings.T("summary.form"), form, t.ForForm(r.formPercent), Icon.Target);
        Ui.StatTile(row2.transform, Strings.T("summary.inPosition"), Format.Duration(r.timeInPositionSeconds), t.text, Icon.Person);
        Ui.StatTile(row2.transform, Strings.T("summary.duration"), Format.Duration(r.durationSec), t.text, Icon.History);
      }
      else
      {
        Ui.StatTile(row1.transform, Strings.T("summary.reps"), Format.Result(r), t.text, Icon.Repeat);
        Ui.StatTile(row1.transform, Strings.T("summary.form"), form, t.ForForm(r.formPercent), Icon.Target);
        Ui.StatTile(row2.transform, Strings.T("summary.duration"), Format.Duration(r.durationSec), t.text, Icon.History);
        Ui.StatTile(row2.transform, Strings.T("summary.avgRep"), r.completedReps > 0 ? r.AverageRepSeconds.ToString("0.0") + " s" : "–", t.text, Icon.Clock);
      }
      _partial.text = r.partialReps > 0 ? Strings.F("summary.partial", r.partialReps) : "";
      Ui.SetActive(_partial, r.partialReps > 0);
      _repChart.Show(r);

      Ui.Clear(_faults);
      if (r.faultCounts == null || r.faultCounts.Length == 0)
      {
        var row = Ui.HStack(_faults, "Clean", 12f, 0f, 0f, TextAnchor.MiddleLeft);
        Ui.IconView(row.transform, Icon.CheckCircle, 24f, t.good);
        Ui.Label(row.transform, Strings.T("summary.clean"), TextStyle.Body);
      }
      else
      {
        foreach (var fault in r.faultCounts.Take(5))
        {
          FaultRow(_faults, fault);
        }
      }

      _saved.text = Strings.T(App.LastSessionSaved ? "summary.saved" : "summary.notSaved");
      _savedIcon.Icon = App.LastSessionSaved ? Icon.CheckCircle : Icon.Warning;
      _savedIcon.color = App.LastSessionSaved ? t.good : t.warn;
      if (good)
      {
        _confetti.Burst(pb ? 140 : 80);
      }
    }

    /// <summary>A fault line: warning icon, the cue, and how many times it was flagged.</summary>
    public static void FaultRow(Transform parent, SessionErrorCount fault)
    {
      var t = Theme.Current;
      var row = Ui.HStack(parent, "Fault", 12f, 0f, 0f, TextAnchor.MiddleLeft);
      Ui.IconView(row.transform, Icon.Warning, 22f, t.warn);
      var text = Ui.Label(row.transform, fault.message, TextStyle.Body);
      Ui.Size(text, -1f, -1f, 1f);
      Ui.Chip(row.transform, "×" + fault.count, Icon.None, Theme.WithAlpha(t.warn, 0.18f), t.warn);
    }

    private void DoAgain()
    {
      var exercise = App.ExerciseById(App.LastSession?.exerciseId) ?? App.Selected;
      App.Nav.Reset(ScreenId.Home);
      App.OpenExercise(exercise);
      App.StartSession(exercise);
    }

    private void Done() => App.Nav.Reset(ScreenId.Home);

    public override bool HandleBack()
    {
      Done();
      return true;
    }

    /// <summary>Selects a rep in the chart (snapshots).</summary>
    public void PreviewSelectRep(int index) => _repChart.Select(index);
  }
}
