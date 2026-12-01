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
  ///   Session history: exercise filter chips, sessions grouped Today / This week / Earlier, each
  ///   card with result, form % and a sparkline of per-rep form. Export (CSV) and clear-all in the
  ///   app bar. Designed empty and storage-error states.
  /// </summary>
  public class HistoryScreen : ScreenBase
  {
    private RectTransform _chips;
    private RectTransform _list;
    private GameObject _chipsScroll;
    private string _filter;
    private bool _dirty = true;

    public override ScreenId Id => ScreenId.History;

    protected override void Build()
    {
      var t = Theme.Current;
      var bar = ScreenChrome.TopBar(Root, Strings.T("history.title"), () => App.Nav.Back(), out _);
      Ui.IconButton(bar.transform, Icon.Share, Strings.T("history.export"), Export);
      Ui.IconButton(bar.transform, Icon.Trash, Strings.T("history.clear.ok"), ConfirmClear);

      // Horizontally scrolling filter chips.
      var chipsArea = Ui.Rect(Root, "Filters");
      Ui.Strip(chipsArea, true, 64f, ScreenChrome.TopBarDp);
      _chipsScroll = chipsArea.gameObject;
      var scroll = chipsArea.gameObject.AddComponent<ScrollRect>();
      scroll.vertical = false;
      scroll.movementType = ScrollRect.MovementType.Clamped;
      var viewport = Ui.Fill(Ui.Rect(chipsArea, "Viewport"));
      viewport.gameObject.AddComponent<RectMask2D>();
      viewport.gameObject.AddComponent<Image>().color = Color.clear;
      scroll.viewport = viewport;
      var row = Ui.HStack(viewport, "Chips", 8f, 16f, 8f, TextAnchor.MiddleLeft);
      _chips = (RectTransform)row.transform;
      _chips.anchorMin = new Vector2(0f, 0f);
      _chips.anchorMax = new Vector2(0f, 1f);
      _chips.pivot = new Vector2(0f, 0.5f);
      _chips.sizeDelta = Vector2.zero;
      row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
      scroll.content = _chips;

      var area = Ui.Rect(Root, "Body");
      Ui.Fill(area, 0f, 0f, 0f, ScreenChrome.TopBarDp + 64f);
      Ui.Scroll(area, "Scroll", out var content, 10f, 16f, 8f);
      content.padding.bottom = Mathf.RoundToInt(t.Dp(32f));
      _list = (RectTransform)content.transform;

      App.History.Changed += () => _dirty = true;
    }

    public override void OnShow()
    {
      // Reset the filter if its exercise has no sessions left.
      if (_filter != null && App.History.Sessions.All(s => s.exerciseId != _filter))
      {
        _filter = null;
      }
      _dirty = false;
      Render();
    }

    private void Update()
    {
      if (_dirty && App != null)
      {
        _dirty = false;
        Render();
      }
    }

    private void Render()
    {
      var t = Theme.Current;
      var sessions = App.History.Sessions;
      RenderChips(sessions);
      Ui.Clear(_list);

      if (!App.History.IsAvailable)
      {
        ScreenChrome.StateBlock(_list, Icon.Warning, t.warn, Strings.T("history.title"), App.History.Error ?? "", out _, out _);
        return;
      }
      if (sessions.Count == 0)
      {
        var block = ScreenChrome.StateBlock(_list, Icon.History, t.primary, Strings.T("history.empty.title"), Strings.T("history.empty.body"), out _, out _);
        var cta = Ui.Button(block.transform, Strings.T("history.empty.cta"), ButtonKind.Primary, () => App.Nav.Reset(ScreenId.Home), Icon.Play);
        Ui.Size(cta, 280f, 52f);
        return;
      }

      var now = DateTime.Now;
      var today = now.Date;
      var weekStart = HistoryStats.WeekStart(now);
      var shown = sessions.Where(s => _filter == null || s.exerciseId == _filter).Reverse().ToList();
      string currentGroup = null;
      foreach (var s in shown)
      {
        var local = s.StartLocal;
        var group = local.Date == today ? "history.today" : local >= weekStart ? "history.week" : "history.earlier";
        if (group != currentGroup)
        {
          currentGroup = group;
          ScreenChrome.Section(_list, Strings.T(group));
        }
        Card(s, now);
      }
    }

    private void RenderChips(IReadOnlyList<SessionRecord> sessions)
    {
      Ui.Clear(_chips);
      var ids = sessions.Select(s => s.exerciseId).Distinct().ToList();
      _chipsScroll.SetActive(ids.Count > 1);
      var all = Ui.Chip(_chips, Strings.T("history.all"), Icon.None, null, null, () => SetFilter(null));
      Ui.SetChipSelected(all, _filter == null);
      foreach (var e in App.Exercises.Where(e => ids.Contains(e.Id)))
      {
        var id = e.Id;
        var chip = Ui.Chip(_chips, e.DisplayName, Icon.None, null, null, () => SetFilter(id));
        Ui.SetChipSelected(chip, _filter == id);
      }
    }

    private void SetFilter(string exerciseId)
    {
      _filter = exerciseId;
      Render();
    }

    private void Card(SessionRecord s, DateTime now)
    {
      var t = Theme.Current;
      var surface = Ui.Box(_list, "Session " + s.sessionId, t.surface, t.radius);
      Ui.Tappable(surface, () =>
      {
        App.DetailSession = s;
        App.Nav.Show(ScreenId.HistoryDetail);
      });
      var row = surface.gameObject.AddComponent<HorizontalLayoutGroup>();
      row.padding = Ui.Pad(16f, 14f);
      row.spacing = t.Dp(12f);
      row.childAlignment = TextAnchor.MiddleLeft;
      row.childControlWidth = true;
      row.childControlHeight = true;
      row.childForceExpandWidth = false;

      var texts = Ui.VStack(surface.transform, "Texts", 4f);
      Ui.Size(texts, -1f, -1f, 1f);
      var name = Ui.Label(texts.transform, s.exerciseName, TextStyle.BodyStrong);
      name.textWrappingMode = TextWrappingModes.NoWrap;
      name.overflowMode = TextOverflowModes.Ellipsis;
      var local = s.StartLocal;
      var when = local.Date == now.Date ? Format.Time(local) : Format.When(local);
      Ui.Label(texts.transform, $"{when} · {Format.Duration(s.durationSec)}", TextStyle.Caption);
      if (!s.IsCompleted)
      {
        Ui.Label(texts.transform, Strings.T("history.stopped"), TextStyle.Caption, t.warn);
      }

      if (s.reps != null && s.reps.Length > 1)
      {
        var spark = Ui.Rect(surface.transform, "Sparkline").gameObject.AddComponent<LineChartGraphic>();
        spark.Sparkline = true;
        spark.SetValues(s.reps.Select(r => r.formScore));
        Ui.Size(spark, 72f, 36f);
      }

      var right = Ui.VStack(surface.transform, "Result", 4f);
      right.childAlignment = TextAnchor.MiddleRight;
      right.childForceExpandWidth = false;
      Ui.Label(right.transform, Format.Result(s), TextStyle.BodyStrong, t.text, TextAlignmentOptions.Right);
      var c = t.ForForm(s.formPercent);
      Ui.Chip(right.transform, Strings.F("history.form", Mathf.RoundToInt(s.formPercent)), Icon.None, Theme.WithAlpha(c, 0.18f), c);
    }

    private void Export() => App.Toast(App.History.ExportCsv(App.History.Sessions.Where(s => _filter == null || s.exerciseId == _filter).ToList()));

    private void ConfirmClear()
    {
      if (App.History.Sessions.Count == 0)
      {
        return;
      }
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
