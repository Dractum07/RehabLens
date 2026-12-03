using System.Linq;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   One stored session: stats, form per rep (labelled axes, 80% target, tap a bar for that
  ///   rep's faults), the exercise's form trend, and the faults flagged. Delete removes it at once
  ///   and offers Undo in a snackbar.
  /// </summary>
  public class HistoryDetailScreen : ScreenBase
  {
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _meta;
    private RectTransform _tiles;
    private RepChartView _repChart;
    private TextMeshProUGUI _noReps;
    private TrendChartView _trend;
    private RectTransform _faults;

    public override ScreenId Id => ScreenId.HistoryDetail;

    protected override void Build()
    {
      var bar = ScreenChrome.TopBar(Root, "", () => App.Nav.Back(), out _title);
      Ui.IconButton(bar.transform, Icon.Trash, Strings.T("common.delete"), Delete);
      var content = ScreenChrome.Body(Root);
      _meta = Ui.Label(content.transform, "", TextStyle.Body, Theme.Current.textMuted);
      _tiles = (RectTransform)Ui.VStack(content.transform, "Tiles", 12f).transform;
      _repChart = RepChartView.Create(content.transform, Strings.T("history.detail.reps"));
      _noReps = Ui.Label(content.transform, Strings.T("history.detail.noReps"), TextStyle.Caption);
      _trend = TrendChartView.Create(content.transform, Strings.T("history.detail.trend"));
      ScreenChrome.Section(content.transform, Strings.T("history.detail.faults"));
      _faults = (RectTransform)Ui.Card(content.transform, "Faults", Theme.Current.surface, 16f, 12f).transform;
    }

    public override void OnShow()
    {
      var s = App.DetailSession;
      if (s == null)
      {
        return;
      }
      var t = Theme.Current;
      _title.text = s.exerciseName;
      var camera = Strings.F("history.detail.camera", Strings.T(s.camera == "front" ? "history.detail.front" : "history.detail.rear"));
      var status = s.IsCompleted ? "" : " · " + Strings.T("history.stopped");
      _meta.text = $"{Format.When(s.StartLocal)} · {camera}{status}";

      Ui.Clear(_tiles);
      var row = Ui.HStack(_tiles, "Row", 12f);
      row.childForceExpandWidth = true;
      Ui.StatTile(row.transform, s.IsHold ? Strings.T("summary.held") : Strings.T("summary.reps"), Format.Result(s), t.text,
        s.IsHold ? Icon.Clock : Icon.Repeat);
      Ui.StatTile(row.transform, Strings.T("summary.form"), Format.Percent(s.formPercent), t.ForForm(s.formPercent), Icon.Target);
      Ui.StatTile(row.transform, Strings.T("summary.duration"), Format.Duration(s.durationSec), t.text, Icon.History);

      _repChart.Show(s);
      Ui.SetActive(_noReps, !s.IsHold && (s.reps == null || s.reps.Length == 0));
      var sameExercise = App.History.Sessions.Where(x => x.exerciseId == s.exerciseId && string.CompareOrdinal(x.startTime, s.startTime) <= 0).ToList();
      _trend.Show(sameExercise.Skip(System.Math.Max(0, sameExercise.Count - 12)).ToList());

      Ui.Clear(_faults);
      if (s.faultCounts == null || s.faultCounts.Length == 0)
      {
        var clean = Ui.HStack(_faults, "Clean", 12f, 0f, 0f, TextAnchor.MiddleLeft);
        Ui.IconView(clean.transform, Icon.CheckCircle, 24f, t.good);
        Ui.Label(clean.transform, Strings.T("history.detail.noFaults"), TextStyle.Body);
      }
      else
      {
        foreach (var fault in s.faultCounts)
        {
          SummaryScreen.FaultRow(_faults, fault);
        }
      }
    }

    private void Delete()
    {
      var deleted = App.History.Delete(App.DetailSession?.sessionId);
      if (deleted == null)
      {
        return;
      }
      App.Nav.Back();
      App.Snackbar.Show(Strings.T("history.deleted"), Strings.T("common.undo"), () => App.History.Restore(deleted), 5f);
    }

    /// <summary>Selects a rep in the chart (snapshots).</summary>
    public void PreviewSelectRep(int index) => _repChart.Select(index);
  }
}
