using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  public enum ButtonKind { Primary, Secondary, Danger, Ghost }

  /// <summary>
  ///   The UI kit: every screen is assembled from these factory methods, so spacing (8 dp grid),
  ///   type scale, colours, corner radii and touch targets (≥ 48 dp) come from <see cref="Theme" />
  ///   and stay consistent. Sizes passed in are dp unless named otherwise.
  /// </summary>
  public static class Ui
  {
    private static Theme T => Theme.Current;

    // Structure -------------------------------------------------------------------------------

    public static RectTransform Rect(Transform parent, string name)
    {
      var go = new GameObject(name, typeof(RectTransform));
      go.layer = parent != null ? parent.gameObject.layer : 5;
      var rt = (RectTransform)go.transform;
      rt.SetParent(parent, false);
      return rt;
    }

    /// <summary>Stretches to the parent with insets in dp (left, bottom, right, top).</summary>
    public static RectTransform Fill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
      rt.anchorMin = Vector2.zero;
      rt.anchorMax = Vector2.one;
      rt.offsetMin = new Vector2(T.Dp(left), T.Dp(bottom));
      rt.offsetMax = new Vector2(-T.Dp(right), -T.Dp(top));
      return rt;
    }

    /// <summary>Anchors to a point of the parent (0..1), with pivot, offset and size in dp.</summary>
    public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 offsetDp, Vector2 sizeDp)
    {
      rt.anchorMin = rt.anchorMax = anchor;
      rt.pivot = pivot;
      rt.anchoredPosition = new Vector2(T.Dp(offsetDp.x), T.Dp(offsetDp.y));
      rt.sizeDelta = new Vector2(T.Dp(sizeDp.x), T.Dp(sizeDp.y));
      return rt;
    }

    /// <summary>Full-width strip at the top (or bottom) of the parent, <paramref name="heightDp" /> tall.</summary>
    public static RectTransform Strip(RectTransform rt, bool top, float heightDp, float insetDp = 0f)
    {
      rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
      rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
      rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
      rt.anchoredPosition = new Vector2(0f, top ? -T.Dp(insetDp) : T.Dp(insetDp));
      rt.sizeDelta = new Vector2(0f, T.Dp(heightDp));
      return rt;
    }

    public static LayoutElement Size(Component c, float widthDp = -1f, float heightDp = -1f, float flexW = -1f, float flexH = -1f)
    {
      var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
      if (widthDp >= 0f)
      {
        le.minWidth = le.preferredWidth = T.Dp(widthDp);
      }
      if (heightDp >= 0f)
      {
        le.minHeight = le.preferredHeight = T.Dp(heightDp);
      }
      le.flexibleWidth = flexW;
      le.flexibleHeight = flexH;
      return le;
    }

    public static VerticalLayoutGroup VStack(Transform parent, string name, float spacingDp, float padH = 0f, float padV = 0f)
    {
      var rt = Rect(parent, name);
      var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
      v.spacing = T.Dp(spacingDp);
      v.padding = Pad(padH, padV);
      v.childControlWidth = true;
      v.childControlHeight = true;
      v.childForceExpandWidth = true;
      v.childForceExpandHeight = false;
      return v;
    }

    public static HorizontalLayoutGroup HStack(Transform parent, string name, float spacingDp, float padH = 0f, float padV = 0f,
      TextAnchor align = TextAnchor.MiddleLeft)
    {
      var rt = Rect(parent, name);
      var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
      h.spacing = T.Dp(spacingDp);
      h.padding = Pad(padH, padV);
      h.childAlignment = align;
      h.childControlWidth = true;
      h.childControlHeight = true;
      h.childForceExpandWidth = false;
      h.childForceExpandHeight = false;
      return h;
    }

    /// <summary>A row that wraps its children (chips) onto more lines when they don't fit.</summary>
    public static FlowLayoutGroup Flow(Transform parent, string name, float spacingDp)
    {
      var rt = Rect(parent, name);
      var flow = rt.gameObject.AddComponent<FlowLayoutGroup>();
      flow.SetSpacing(T.Dp(spacingDp), T.Dp(spacingDp));
      return flow;
    }

    public static RectOffset Pad(float horizontalDp, float verticalDp)
    {
      var h = Mathf.RoundToInt(T.Dp(horizontalDp));
      var v = Mathf.RoundToInt(T.Dp(verticalDp));
      return new RectOffset(h, h, v, v);
    }

    public static RectTransform Spacer(Transform parent, float heightDp = 0f, bool flexible = false)
    {
      var rt = Rect(parent, "Spacer");
      Size(rt, -1f, heightDp, -1f, flexible ? 1f : -1f);
      return rt;
    }

    /// <summary>A vertical scroll view filling its parent; children go into <paramref name="content" /> (a VerticalLayoutGroup).</summary>
    public static ScrollRect Scroll(Transform parent, string name, out VerticalLayoutGroup content, float spacingDp = 12f, float padH = 16f, float padV = 16f)
    {
      var root = Fill(Rect(parent, name));
      var scroll = root.gameObject.AddComponent<ScrollRect>();
      scroll.horizontal = false;
      scroll.movementType = ScrollRect.MovementType.Elastic;
      scroll.scrollSensitivity = T.Dp(24f);
      scroll.inertia = true;
      scroll.decelerationRate = 0.12f;
      var viewport = Fill(Rect(root, "Viewport"));
      viewport.gameObject.AddComponent<RectMask2D>();
      // RectMask2D doesn't need a graphic, but drags start on raycast targets: add an invisible one.
      var hit = viewport.gameObject.AddComponent<Image>();
      hit.color = Color.clear;
      scroll.viewport = viewport;

      content = VStack(viewport, "Content", spacingDp, padH, padV);
      var crt = (RectTransform)content.transform;
      crt.anchorMin = new Vector2(0f, 1f);
      crt.anchorMax = new Vector2(1f, 1f);
      crt.pivot = new Vector2(0.5f, 1f);
      crt.sizeDelta = Vector2.zero;
      content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
      scroll.content = crt;
      return scroll;
    }

    // Visuals ---------------------------------------------------------------------------------

    /// <summary>A coloured rectangle, rounded when <paramref name="radiusDp" /> &gt; 0.</summary>
    public static Image Box(Transform parent, string name, Color color, float radiusDp = 0f, bool raycast = false)
    {
      var rt = Rect(parent, name);
      var img = rt.gameObject.AddComponent<Image>();
      Paint(img, color, radiusDp);
      img.raycastTarget = raycast;
      return img;
    }

    public static void Paint(Image img, Color color, float radiusDp)
    {
      img.color = color;
      if (radiusDp > 0f)
      {
        img.sprite = UiSprites.RoundedRect(T.Dp(radiusDp));
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
      }
      else
      {
        img.sprite = UiSprites.White;
        img.type = Image.Type.Simple;
      }
    }

    public static Image Circle(Transform parent, string name, Color color, float diameterDp)
    {
      var img = Box(parent, name, color);
      img.sprite = UiSprites.Circle;
      img.preserveAspect = true;
      if (diameterDp > 0f)
      {
        Size(img, diameterDp, diameterDp);
        img.rectTransform.sizeDelta = new Vector2(T.Dp(diameterDp), T.Dp(diameterDp));
      }
      return img;
    }

    public static Image Divider(Transform parent)
    {
      var img = Box(parent, "Divider", T.divider);
      Size(img, -1f, 1f);
      return img;
    }

    public static TextMeshProUGUI Label(Transform parent, string text, TextStyle style, Color? color = null,
      TextAlignmentOptions align = TextAlignmentOptions.Left, string name = null)
    {
      var rt = Rect(parent, name ?? "Text");
      var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
      tmp.font = T.Font;
      tmp.text = text ?? "";
      tmp.color = color ?? (style == TextStyle.Caption || style == TextStyle.Overline ? T.textMuted : T.text);
      tmp.alignment = align;
      tmp.richText = true;
      tmp.raycastTarget = false;
      tmp.textWrappingMode = TextWrappingModes.Normal;
      tmp.overflowMode = TextOverflowModes.Overflow;
      tmp.fontStyle = Theme.IsBold(style) ? FontStyles.Bold : FontStyles.Normal;
      if (style == TextStyle.Overline)
      {
        tmp.fontStyle |= FontStyles.UpperCase;
        tmp.characterSpacing = 6f;
      }
      if (style == TextStyle.Display || style == TextStyle.Counter)
      {
        tmp.lineSpacing = -10f;
      }
      var scaled = rt.gameObject.AddComponent<ScaledText>();
      scaled.Sp = T.Size(style);
      return tmp;
    }

    public static IconGraphic IconView(Transform parent, Icon icon, float sizeDp, Color color)
    {
      var rt = Rect(parent, "Icon " + icon);
      var g = rt.gameObject.AddComponent<IconGraphic>();
      g.Icon = icon;
      g.color = color;
      rt.sizeDelta = new Vector2(T.Dp(sizeDp), T.Dp(sizeDp));
      Size(g, sizeDp, sizeDp);
      return g;
    }

    // Controls --------------------------------------------------------------------------------

    /// <summary>A filled button at least 52 dp tall with an optional leading icon.</summary>
    public static Button Button(Transform parent, string label, ButtonKind kind, Action onClick, Icon icon = Icon.None, float heightDp = 52f)
    {
      var (bg, fg) = ButtonColors(kind);
      var img = Box(parent, "Button " + label, bg, heightDp * 0.5f, true);
      var button = img.gameObject.AddComponent<Button>();
      button.transition = Selectable.Transition.None;
      button.onClick.AddListener(() => onClick?.Invoke());
      img.gameObject.AddComponent<PressFeedback>();
      Size(img, -1f, Mathf.Max(heightDp, T.touchTarget));

      var row = HStack(img.transform, "Content", 8f, 20f, 0f, TextAnchor.MiddleCenter);
      Fill((RectTransform)row.transform);
      if (icon != Icon.None)
      {
        IconView(row.transform, icon, 22f, fg);
      }
      var text = Label(row.transform, label, TextStyle.Button, fg, TextAlignmentOptions.Center, "Label");
      text.textWrappingMode = TextWrappingModes.NoWrap;
      return button;
    }

    public static (Color bg, Color fg) ButtonColors(ButtonKind kind)
    {
      switch (kind)
      {
        case ButtonKind.Primary: return (T.primary, T.textOnAccent);
        case ButtonKind.Danger: return (T.badStrong, Color.white);
        case ButtonKind.Ghost: return (Color.clear, T.primary);
        default: return (T.surfaceRaised, T.text);
      }
    }

    public static void SetButtonLabel(Button button, string label)
    {
      var text = button.GetComponentInChildren<TMP_Text>(true);
      if (text != null && text.text != label)
      {
        text.text = label;
      }
    }

    /// <summary>A round icon-only button; 48 dp touch target. <paramref name="accessibleName" /> labels it for testing/screen readers.</summary>
    public static Button IconButton(Transform parent, Icon icon, string accessibleName, Action onClick, Color? background = null,
      Color? tint = null, float sizeDp = 48f, float iconDp = 24f)
    {
      var img = Circle(parent, "IconButton " + accessibleName, background ?? Color.clear, sizeDp);
      img.raycastTarget = true;
      var button = img.gameObject.AddComponent<Button>();
      button.transition = Selectable.Transition.None;
      button.onClick.AddListener(() => onClick?.Invoke());
      img.gameObject.AddComponent<PressFeedback>();
      img.gameObject.AddComponent<AccessibleLabel>().Label = accessibleName;
      var g = IconView(img.transform, icon, iconDp, tint ?? T.text);
      Place(g.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconDp, iconDp));
      return button;
    }

    /// <summary>A rounded surface with a vertical stack inside (padding 16 dp, spacing 8 dp).</summary>
    public static VerticalLayoutGroup Card(Transform parent, string name, Color? color = null, float padDp = 16f, float spacingDp = 8f)
    {
      var img = Box(parent, name, color ?? T.surface, T.radius);
      var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
      v.padding = Pad(padDp, padDp);
      v.spacing = T.Dp(spacingDp);
      v.childControlWidth = true;
      v.childControlHeight = true;
      v.childForceExpandWidth = true;
      v.childForceExpandHeight = false;
      return v;
    }

    /// <summary>Makes a card (or any Image) tappable with press feedback.</summary>
    public static Button Tappable(Image surface, Action onClick)
    {
      surface.raycastTarget = true;
      var button = surface.gameObject.AddComponent<Button>();
      button.transition = Selectable.Transition.None;
      button.onClick.AddListener(() => onClick?.Invoke());
      surface.gameObject.AddComponent<PressFeedback>();
      return button;
    }

    /// <summary>A small pill: icon + text. Selectable chips (filters) use <see cref="SetChipSelected" />.</summary>
    public static Image Chip(Transform parent, string text, Icon icon = Icon.None, Color? background = null, Color? foreground = null, Action onClick = null)
    {
      var fg = foreground ?? T.text;
      var img = Box(parent, "Chip " + text, background ?? T.surfaceRaised, 16f, onClick != null);
      var row = img.gameObject.AddComponent<HorizontalLayoutGroup>();
      row.padding = Pad(12f, 6f);
      row.spacing = T.Dp(6f);
      row.childAlignment = TextAnchor.MiddleCenter;
      row.childControlWidth = true;
      row.childControlHeight = true;
      row.childForceExpandWidth = false;
      row.childForceExpandHeight = false;
      if (icon != Icon.None)
      {
        IconView(img.transform, icon, 16f, fg);
      }
      var label = Label(img.transform, text, TextStyle.Caption, fg, TextAlignmentOptions.Center, "Label");
      label.textWrappingMode = TextWrappingModes.NoWrap;
      label.fontStyle = FontStyles.Bold;
      if (onClick != null)
      {
        Tappable(img, onClick);
        // Tappable chips keep the 48 dp touch target.
        Size(img, -1f, T.touchTarget);
      }
      return img;
    }

    public static void SetChipSelected(Image chip, bool selected)
    {
      var fg = selected ? T.textOnAccent : T.text;
      chip.color = selected ? T.primary : T.surfaceRaised;
      foreach (var g in chip.GetComponentsInChildren<Graphic>(true))
      {
        if (g != chip)
        {
          g.color = fg;
        }
      }
    }

    /// <summary>A settings row: title, optional description, and a switch on the right. The whole row toggles.</summary>
    public static SwitchControl SwitchRow(Transform parent, Icon icon, string title, string description, bool value, Action<bool> changed)
    {
      var row = HStack(parent, "Switch " + title, 16f, 0f, 8f, TextAnchor.MiddleLeft);
      Size(row, -1f, -1f);
      row.GetComponent<LayoutElement>().minHeight = T.Dp(T.touchTarget + 8f);
      var hit = row.gameObject.AddComponent<Image>();
      hit.color = Color.clear;
      if (icon != Icon.None)
      {
        IconView(row.transform, icon, 24f, T.textMuted);
      }
      var texts = VStack(row.transform, "Texts", 2f);
      Size(texts, -1f, -1f, 1f);
      Label(texts.transform, title, TextStyle.Body);
      if (!string.IsNullOrEmpty(description))
      {
        Label(texts.transform, description, TextStyle.Caption);
      }

      var track = Box(row.transform, "Track", T.surfaceRaised, 16f);
      Size(track, 52f, 32f);
      track.rectTransform.sizeDelta = new Vector2(T.Dp(52f), T.Dp(32f));
      var knob = Circle(track.transform, "Knob", Color.white, 26f);
      Place(knob.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(26f, 26f));
      var sw = row.gameObject.AddComponent<SwitchControl>();
      sw.IsOn = value;
      sw.Init(track, knob.rectTransform);
      sw.Changed += changed;
      return sw;
    }

    /// <summary>A themed 0..1 slider with a 28 dp thumb and a 48 dp tall touch area.</summary>
    public static Slider Slider(Transform parent, string name, float value, Action<float> changed)
    {
      var root = Rect(parent, name);
      Size(root, -1f, 48f);
      var hit = root.gameObject.AddComponent<Image>();
      hit.color = Color.clear;
      var slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
      slider.transition = Selectable.Transition.None;

      var track = Box(root, "Track", T.surfaceRaised, 3f);
      track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
      track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
      track.rectTransform.sizeDelta = new Vector2(-T.Dp(28f), T.Dp(6f));
      var fillArea = Rect(root, "Fill Area");
      fillArea.anchorMin = new Vector2(0f, 0.5f);
      fillArea.anchorMax = new Vector2(1f, 0.5f);
      fillArea.sizeDelta = new Vector2(-T.Dp(28f), T.Dp(6f));
      var fill = Box(fillArea, "Fill", T.primary, 3f);
      fill.rectTransform.sizeDelta = Vector2.zero;
      var handleArea = Rect(root, "Handle Area");
      Fill(handleArea, 14f, 0f, 14f, 0f);
      var handle = Circle(handleArea, "Handle", Color.white, 28f);
      handle.rectTransform.sizeDelta = new Vector2(T.Dp(28f), T.Dp(28f));

      slider.fillRect = fill.rectTransform;
      slider.handleRect = handle.rectTransform;
      slider.targetGraphic = handle;
      slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
      slider.minValue = 0f;
      slider.maxValue = 1f;
      slider.SetValueWithoutNotify(value);
      slider.onValueChanged.AddListener(v => changed?.Invoke(v));
      return slider;
    }

    /// <summary>A labelled stat tile: big value, caption underneath.</summary>
    public static TextMeshProUGUI StatTile(Transform parent, string caption, string value, Color? valueColor = null, Icon icon = Icon.None)
    {
      var card = Card(parent, "Tile " + caption, T.surface, 14f, 4f);
      // Equal widths in a row whatever the value's length: tiny preferred width, all space flexible.
      var le = Size(card, -1f, -1f, 1f);
      le.preferredWidth = 1f;
      le.minWidth = 0f;
      if (icon != Icon.None)
      {
        IconView(card.transform, icon, 20f, valueColor ?? T.textMuted);
      }
      var v = Label(card.transform, value, TextStyle.Title, valueColor ?? T.text, TextAlignmentOptions.Left, "Value");
      Label(card.transform, caption, TextStyle.Caption, T.textMuted, TextAlignmentOptions.Left, "Caption");
      return v;
    }

    public static void SetActive(Component c, bool active)
    {
      if (c != null && c.gameObject.activeSelf != active)
      {
        c.gameObject.SetActive(active);
      }
    }

    public static void Clear(Transform t)
    {
      for (var i = t.childCount - 1; i >= 0; i--)
      {
        var child = t.GetChild(i).gameObject;
        child.SetActive(false);
        if (Application.isPlaying)
        {
          UnityEngine.Object.Destroy(child);
        }
        else
        {
          UnityEngine.Object.DestroyImmediate(child);
        }
      }
    }
  }
}
