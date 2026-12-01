using System.Collections.Generic;
using UnityEngine;

namespace RehabLens.UI
{
  /// <summary>
  ///   Procedurally generated, anti-aliased white sprites (tinted by Image.color), so the UI needs no
  ///   texture assets: a 9-sliced rounded rectangle per radius, a circle, a ring and a vertical
  ///   gradient for the camera bars. Generated once and cached for the app's lifetime.
  /// </summary>
  public static class UiSprites
  {
    private static readonly Dictionary<int, Sprite> Rounded = new Dictionary<int, Sprite>();
    private static Sprite _circle;
    private static Sprite _gradientDown;
    private static Sprite _gradientUp;
    private static Sprite _white;

    /// <summary>A rounded rectangle with corner radius <paramref name="radius" /> canvas units (use Image.Type.Sliced, pixelsPerUnitMultiplier 1).</summary>
    public static Sprite RoundedRect(float radius)
    {
      var r = Mathf.Clamp(Mathf.RoundToInt(radius), 1, 256);
      if (Rounded.TryGetValue(r, out var cached) && cached != null)
      {
        return cached;
      }
      var size = r * 2 + 4;
      var tex = NewTexture(size, size, "RoundedRect" + r);
      var pixels = new Color32[size * size];
      var c = new Vector2(size * 0.5f, size * 0.5f);
      var half = size * 0.5f;
      for (var y = 0; y < size; y++)
      {
        for (var x = 0; x < size; x++)
        {
          // Signed distance to a rounded box filling the texture.
          var p = new Vector2(Mathf.Abs(x + 0.5f - c.x), Mathf.Abs(y + 0.5f - c.y));
          var q = p - new Vector2(half - r, half - r);
          var outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
          pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - outside) * 255f));
        }
      }
      tex.SetPixels32(pixels);
      tex.Apply(false, true);
      var border = r + 1;
      var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
        new Vector4(border, border, border, border));
      sprite.name = tex.name;
      Rounded[r] = sprite;
      return sprite;
    }

    public static Sprite Circle
    {
      get
      {
        if (_circle != null)
        {
          return _circle;
        }
        const int size = 256;
        var tex = NewTexture(size, size, "Circle");
        var pixels = new Color32[size * size];
        var radius = size * 0.5f - 1f;
        for (var y = 0; y < size; y++)
        {
          for (var x = 0; x < size; x++)
          {
            var d = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude - radius;
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
          }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        _circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        _circle.name = "Circle";
        return _circle;
      }
    }

    /// <summary>Opaque at the top, transparent at the bottom (for the bar over the camera image).</summary>
    public static Sprite GradientDown => _gradientDown != null ? _gradientDown : _gradientDown = Gradient(true);

    /// <summary>Transparent at the top, opaque at the bottom.</summary>
    public static Sprite GradientUp => _gradientUp != null ? _gradientUp : _gradientUp = Gradient(false);

    public static Sprite White
    {
      get
      {
        if (_white != null)
        {
          return _white;
        }
        var tex = NewTexture(4, 4, "White");
        var pixels = new Color32[16];
        for (var i = 0; i < pixels.Length; i++)
        {
          pixels[i] = new Color32(255, 255, 255, 255);
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(1, 1, 1, 1));
        _white.name = "White";
        return _white;
      }
    }

    private static Sprite Gradient(bool opaqueTop)
    {
      const int height = 64;
      var tex = NewTexture(4, height, opaqueTop ? "GradientDown" : "GradientUp");
      var pixels = new Color32[4 * height];
      for (var y = 0; y < height; y++)
      {
        var t = y / (height - 1f);
        // Smoothstep so the fade has no visible edge.
        var a = opaqueTop ? t : 1f - t;
        a = a * a * (3f - 2f * a);
        for (var x = 0; x < 4; x++)
        {
          pixels[y * 4 + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
      }
      tex.SetPixels32(pixels);
      tex.Apply(false, true);
      var sprite = Sprite.Create(tex, new Rect(0, 0, 4, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
      sprite.name = tex.name;
      return sprite;
    }

    private static Texture2D NewTexture(int width, int height, string name) => new Texture2D(width, height, TextureFormat.RGBA32, false)
    {
      name = name,
      wrapMode = TextureWrapMode.Clamp,
      filterMode = FilterMode.Bilinear,
      hideFlags = HideFlags.DontSave,
    };
  }
}
