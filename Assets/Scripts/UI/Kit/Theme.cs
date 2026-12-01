using TMPro;
using UnityEngine;

namespace RehabLens.UI
{
  public enum TextStyle { Display, Title, Heading, Body, BodyStrong, Caption, Overline, Button, Counter }

  /// <summary>
  ///   The design tokens: colours, type scale, spacing and radii. One asset
  ///   (Assets/RehabLens/UI/Theme.asset, made by RehabLens > UI > Set Up UI Assets) is assigned to
  ///   the app root; every screen is built from it through <see cref="Ui" />, so a colour or size
  ///   changes in one place. Sizes are in dp/sp and converted with <see cref="Dp" />: the canvas is
  ///   1080 units wide (CanvasScaler 1080x2400, match 0.5), i.e. about 2.6 units per dp on a typical
  ///   phone. Colours meet WCAG AA (4.5:1) for text on Background and Surface.
  /// </summary>
  [CreateAssetMenu(menuName = "RehabLens/UI Theme", fileName = "Theme")]
  public class Theme : ScriptableObject
  {
    [Header("Fonts")]
    public TMP_FontAsset font;
    [Tooltip("Optional bold face; without it TMP uses synthetic bold.")]
    public TMP_FontAsset boldFont;

    [Header("Surfaces")]
    public Color background = Hex(0x0E1116);
    public Color surface = Hex(0x171C24);
    public Color surfaceRaised = Hex(0x222936);
    public Color divider = new Color(1f, 1f, 1f, 0.08f);
    public Color scrim = new Color(0f, 0f, 0f, 0.72f);
    [Tooltip("Bars drawn over the camera image.")]
    public Color cameraBar = new Color(0.03f, 0.04f, 0.06f, 0.62f);

    [Header("Text")]
    public Color text = Hex(0xF2F5F8);
    public Color textMuted = Hex(0xA9B4C2);
    public Color textOnAccent = Hex(0x07111F);

    [Header("Accent and status")]
    public Color primary = Hex(0x5AB0FF);
    public Color primaryPressed = Hex(0x3C8FDD);
    public Color good = Hex(0x3DDC84);
    public Color warn = Hex(0xFFB547);
    public Color bad = Hex(0xFF6B6B);
    [Tooltip("Filled danger surfaces (buttons, fault banner); white text on it is ≥ 4.5:1.")]
    public Color badStrong = Hex(0xC62828);

    [Header("Type scale (sp)")]
    public float display = 34f;
    public float title = 26f;
    public float heading = 20f;
    public float body = 16f;
    public float caption = 13f;
    public float overline = 12f;
    public float button = 16f;
    public float counter = 64f;

    [Header("Metrics")]
    [Tooltip("Canvas units per dp.")]
    public float unitsPerDp = 2.625f;
    [Tooltip("Spacing grid step (dp).")]
    public float grid = 8f;
    public float radius = 16f;
    public float radiusSmall = 10f;
    [Tooltip("Minimum touch target (dp).")]
    public float touchTarget = 48f;
    [Tooltip("Text size multiplier when 'Larger text' is on.")]
    public float largeTextScale = 1.25f;
    [Tooltip("Standard transition length.")]
    public float transitionSeconds = 0.2f;

    private static Theme _current;

    /// <summary>The active theme (a default-valued one if none was assigned).</summary>
    public static Theme Current
    {
      get
      {
        if (_current == null)
        {
          _current = CreateInstance<Theme>();
          _current.hideFlags = HideFlags.DontSave;
        }
        return _current;
      }
      set => _current = value;
    }

    public TMP_FontAsset Font => font != null ? font : TMP_Settings.defaultFontAsset;

    /// <summary>dp → canvas units.</summary>
    public float Dp(float dp) => dp * unitsPerDp;

    /// <summary>Grid steps → canvas units (Space(2) = 16 dp).</summary>
    public float Space(float steps) => Dp(grid * steps);

    public float Size(TextStyle style)
    {
      switch (style)
      {
        case TextStyle.Display: return display;
        case TextStyle.Title: return title;
        case TextStyle.Heading: return heading;
        case TextStyle.Caption: return caption;
        case TextStyle.Overline: return overline;
        case TextStyle.Button: return button;
        case TextStyle.Counter: return counter;
        default: return body;
      }
    }

    public static bool IsBold(TextStyle style) =>
      style == TextStyle.Display || style == TextStyle.Title || style == TextStyle.Heading || style == TextStyle.BodyStrong
      || style == TextStyle.Button || style == TextStyle.Counter || style == TextStyle.Overline;

    /// <summary>Good / so-so / poor form colour for a 0-100 score.</summary>
    public Color ForForm(float percent) => percent >= 80f ? good : percent >= 50f ? warn : bad;

    public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    private static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
  }
}
