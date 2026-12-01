using System;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.App
{
  /// <summary>Shared page structure: the top app bar and a scrolling body, so every screen lines up.</summary>
  public static class ScreenChrome
  {
    public const float TopBarDp = 64f;

    /// <summary>A 64 dp app bar at the top of <paramref name="screen" /> with a back button (when <paramref name="onBack" /> is set) and title.</summary>
    public static HorizontalLayoutGroup TopBar(RectTransform screen, string title, Action onBack, out TextMeshProUGUI titleText)
    {
      var bar = Ui.HStack(screen, "Top Bar", 8f, 8f, 0f, TextAnchor.MiddleLeft);
      Ui.Strip((RectTransform)bar.transform, true, TopBarDp);
      if (onBack != null)
      {
        Ui.IconButton(bar.transform, Icon.Back, Strings.T("common.back"), onBack);
      }
      else
      {
        Ui.Spacer(bar.transform).GetComponent<LayoutElement>().preferredWidth = Theme.Current.Dp(8f);
      }
      titleText = Ui.Label(bar.transform, title, TextStyle.Heading, null, TextAlignmentOptions.Left, "Title");
      titleText.textWrappingMode = TextWrappingModes.NoWrap;
      titleText.overflowMode = TextOverflowModes.Ellipsis;
      Ui.Size(titleText, -1f, -1f, 1f);
      return bar;
    }

    /// <summary>A scroll view below the top bar (and above an optional bottom bar of <paramref name="bottomDp" />).</summary>
    public static VerticalLayoutGroup Body(RectTransform screen, float bottomDp = 0f, float spacingDp = 16f)
    {
      var area = Ui.Rect(screen, "Body");
      Ui.Fill(area, 0f, bottomDp, 0f, TopBarDp);
      Ui.Scroll(area, "Scroll", out var content, spacingDp, 16f, 8f);
      content.padding.bottom = Mathf.RoundToInt(Theme.Current.Dp(24f));
      return content;
    }

    /// <summary>A bottom action bar of <paramref name="heightDp" /> with a top divider; children stretch evenly.</summary>
    public static HorizontalLayoutGroup BottomBar(RectTransform screen, float heightDp = 84f)
    {
      var bg = Ui.Box(screen, "Bottom Bar", Theme.Current.background);
      Ui.Strip(bg.rectTransform, false, heightDp);
      var line = Ui.Box(bg.transform, "Divider", Theme.Current.divider);
      Ui.Strip(line.rectTransform, true, 1f);
      var row = Ui.HStack(bg.transform, "Buttons", 12f, 16f, 16f, TextAnchor.MiddleCenter);
      Ui.Fill((RectTransform)row.transform);
      row.childForceExpandWidth = true;
      return row;
    }

    /// <summary>A section heading (overline style) inside a scrolling body.</summary>
    public static TextMeshProUGUI Section(Transform parent, string text)
    {
      var label = Ui.Label(parent, text, TextStyle.Overline, Theme.Current.textMuted, TextAlignmentOptions.Left, "Section " + text);
      label.margin = new Vector4(Theme.Current.Dp(4f), Theme.Current.Dp(8f), 0f, 0f);
      return label;
    }

    /// <summary>A centred "state" block: big icon, title, message and optional buttons (empty, error, permission states).</summary>
    public static VerticalLayoutGroup StateBlock(Transform parent, Icon icon, Color iconColor, string title, string message,
      out TextMeshProUGUI titleText, out TextMeshProUGUI messageText)
    {
      var t = Theme.Current;
      var block = Ui.VStack(parent, "State " + icon, 12f, 24f, 24f);
      block.childAlignment = TextAnchor.MiddleCenter;
      var badge = Ui.Circle(block.transform, "Badge", Theme.WithAlpha(iconColor, 0.16f), 96f);
      var badgeLe = badge.GetComponent<LayoutElement>();
      badgeLe.flexibleWidth = 0f;
      block.childForceExpandWidth = false;
      block.childControlWidth = true;
      var g = Ui.IconView(badge.transform, icon, 48f, iconColor);
      Ui.Place(g.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
      titleText = Ui.Label(block.transform, title, TextStyle.Title, t.text, TextAlignmentOptions.Center, "Title");
      messageText = Ui.Label(block.transform, message, TextStyle.Body, t.textMuted, TextAlignmentOptions.Center, "Message");
      Ui.Size(titleText, 320f, -1f);
      Ui.Size(messageText, 320f, -1f);
      return block;
    }
  }
}
