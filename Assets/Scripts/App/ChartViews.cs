using System.Globalization;
using System.Linq;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   Labelled chart cards: a y axis (Form %, 0/50/100), the x axis caption, a dashed 80% target
  ///   in the legend, and for the per-rep chart a detail line that shows the tapped rep's time,
  ///   form and faults.
  /// </summary>
  public sealed class RepChartView
  {
    private BarChartGraphic _chart;
    private TextMeshProUGUI _first;
    private TextMeshProUGUI _last;
    private TextMeshProUGUI _detail;
    private GameObject _root;
    private SessionRepEntry[] _reps = new SessionRepEntry[0];

    public static RepChartView Create(Transform parent, string title)
    {
      var view = new RepChartView();
      var card = ChartCard(parent, title, Strings.T("chart.repAxis"), out var plot, out view._first, out view._last);
      view._root = card.gameObject;
      view._chart = Ui.Rect(plot, "Bars").gameObject.AddComponent<BarChartGraphic>();
      Ui.Fill(view._chart.rectTransform);
      view._chart.BarSelected += view.OnSelected;
      view._detail = Ui.Label(card.transform, Strings.T("chart.tapHint"), TextStyle.Body, Theme.Current.textMuted, TextAlignmentOptions.Left, "Detail");
      return view;
    }

    public void Show(SessionRecord record)
    {
      _reps = record?.reps ?? new SessionRepEntry[0];
      _root.SetActive(_reps.Length > 0);
      _chart.SetValues(_reps.Select(r => r.formScore));
      _first.text = _reps.Length > 0 ? _reps[0].index.ToString(CultureInfo.InvariantCulture) : "";
      _last.text = _reps.Length > 1 ? _reps[_reps.Length - 1].index.ToString(CultureInfo.InvariantCulture) : "";
      _detail.text = Strings.T("chart.tapHint");
      _detail.color = Theme.Current.textMuted;
    }

    /// <summary>Selects a rep as if tapped (snapshots).</summary>
    public void Select(int index)
    {
      if (index >= 0 && index < _reps.Length)
      {
        _chart.Selected = index;
        OnSelected(index);
      }
    }

    private void OnSelected(int index)
    {
      var rep = _reps[index];
      var line = Strings.F("history.detail.rep", rep.index, rep.duration.ToString("0.0", CultureInfo.CurrentCulture), Mathf.RoundToInt(rep.formScore));
      var faults = rep.faults != null && rep.faults.Length > 0
        ? Strings.F("history.detail.repFaults", string.Join("; ", rep.faults))
        : Strings.T("history.detail.repClean");
      _detail.text = $"<b>{line}</b>\n{faults}";
      _detail.color = Theme.Current.text;
    }

    /// <summary>A card with a title, a legend (dashed 80% target), y-axis labels and an x-axis caption around a plot area.</summary>
    internal static VerticalLayoutGroup ChartCard(Transform parent, string title, string xAxis, out RectTransform plot,
      out TextMeshProUGUI firstX, out TextMeshProUGUI lastX)
    {
      var t = Theme.Current;
      var card = Ui.Card(parent, "Chart " + title, t.surface, 16f, 10f);
      var head = Ui.HStack(card.transform, "Head", 8f);
      var titleText = Ui.Label(head.transform, title, TextStyle.BodyStrong);
      Ui.Size(titleText, -1f, -1f, 1f);
      var legend = Ui.Label(head.transform, "- - " + Strings.T("chart.target"), TextStyle.Caption, t.textMuted, TextAlignmentOptions.Right);
      legend.textWrappingMode = TextWrappingModes.NoWrap;

      var body = Ui.HStack(card.transform, "Body", 6f, 0f, 0f, TextAnchor.UpperLeft);
      body.childForceExpandHeight = true;
      Ui.Size(body, -1f, 170f);
      var axis = Ui.Rect(body.transform, "Y Axis");
      Ui.Size(axis, 34f, 170f);
      YLabel(axis, "100", 1f);
      YLabel(axis, "50", 0.5f);
      YLabel(axis, "0", 0f);
      plot = Ui.Rect(body.transform, "Plot");
      Ui.Size(plot, -1f, 170f, 1f);

      var xRow = Ui.HStack(card.transform, "X Axis", 4f);
      xRow.padding.left = Mathf.RoundToInt(t.Dp(40f));
      firstX = Ui.Label(xRow.transform, "", TextStyle.Caption, t.textMuted, TextAlignmentOptions.Left);
      Ui.Size(firstX, -1f, -1f, 1f);
      Ui.Label(xRow.transform, xAxis, TextStyle.Caption, t.textMuted, TextAlignmentOptions.Center).textWrappingMode = TextWrappingModes.NoWrap;
      lastX = Ui.Label(xRow.transform, "", TextStyle.Caption, t.textMuted, TextAlignmentOptions.Right);
      Ui.Size(lastX, -1f, -1f, 1f);
      var yCaption = Ui.Label(card.transform, Strings.T("chart.formAxis"), TextStyle.Caption, t.textMuted);
      yCaption.margin = new Vector4(0f, -t.Dp(4f), 0f, 0f);
      return card;
    }

    private static void YLabel(RectTransform axis, string text, float y)
    {
      var label = Ui.Label(axis, text, TextStyle.Caption, Theme.Current.textMuted, TextAlignmentOptions.Right);
      var rt = label.rectTransform;
      rt.anchorMin = new Vector2(0f, y);
      rt.anchorMax = new Vector2(1f, y);
      rt.pivot = new Vector2(1f, 0.5f);
      rt.sizeDelta = new Vector2(0f, Theme.Current.Dp(18f));
      rt.anchoredPosition = Vector2.zero;
    }
  }

  /// <summary>Form % across the sessions of one exercise (oldest → newest), with the same axes as the rep chart.</summary>
  public sealed class TrendChartView
  {
    private LineChartGraphic _chart;
    private TextMeshProUGUI _first;
    private TextMeshProUGUI _last;
    private GameObject _root;

    public static TrendChartView Create(Transform parent, string title)
    {
      var view = new TrendChartView();
      var card = RepChartView.ChartCard(parent, title, Strings.T("chart.sessionAxis"), out var plot, out view._first, out view._last);
      view._root = card.gameObject;
      view._chart = Ui.Rect(plot, "Line").gameObject.AddComponent<LineChartGraphic>();
      Ui.Fill(view._chart.rectTransform);
      return view;
    }

    public void Show(System.Collections.Generic.IReadOnlyList<SessionRecord> sessions)
    {
      _root.SetActive(sessions.Count > 1);
      _chart.SetValues(sessions.Select(s => s.formPercent));
      if (sessions.Count > 1)
      {
        _first.text = Format.ShortDate(sessions[0].StartLocal);
        _last.text = Format.ShortDate(sessions[sessions.Count - 1].StartLocal);
      }
    }
  }
}
