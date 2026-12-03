using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   A full-screen glow along the screen edges, fading inwards: held red while a form fault is
  ///   active, a short green pulse on a clean rep. Peripheral, so it is noticed from 3 m away
  ///   without covering the person. Colour is never the only signal (the banner has an icon and text).
  /// </summary>
  [RequireComponent(typeof(CanvasRenderer))]
  public class EdgeGlow : MaskableGraphic
  {
    [SerializeField] private float _width = 70f;
    [SerializeField] private float _fadeSeconds = 0.2f;

    private Color _holdColor;
    private bool _holding;
    private Color _pulseColor;
    private float _pulseStart = float.NegativeInfinity;
    private float _pulseSeconds = 0.6f;
    private float _alpha;
    private Color _shownColor;

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
      color = Color.clear;
    }

    /// <summary>Glow steadily in <paramref name="c" /> until <see cref="Release" />.</summary>
    public void Hold(Color c)
    {
      _holding = true;
      _holdColor = c;
    }

    public void Release() => _holding = false;

    public void Pulse(Color c, float seconds = 0.6f)
    {
      _pulseColor = c;
      _pulseSeconds = seconds;
      _pulseStart = Time.unscaledTime;
    }

    public void Clear()
    {
      _holding = false;
      _pulseStart = float.NegativeInfinity;
      _alpha = 0f;
      color = Color.clear;
    }

    private void Update()
    {
      var now = Time.unscaledTime;
      var pulse = (now - _pulseStart) / _pulseSeconds;
      float target;
      Color c;
      if (_holding)
      {
        target = 1f;
        c = _holdColor;
      }
      else if (pulse >= 0f && pulse < 1f)
      {
        // Quick rise, slow fall.
        target = pulse < 0.2f ? pulse / 0.2f : 1f - (pulse - 0.2f) / 0.8f;
        c = _pulseColor;
        _alpha = target;
      }
      else
      {
        target = 0f;
        c = _shownColor;
      }
      _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, _fadeSeconds));
      _shownColor = c;
      var next = new Color(c.r, c.g, c.b, c.a * _alpha);
      if (next != color)
      {
        color = next;
      }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
      vh.Clear();
      var r = rectTransform.rect;
      var w = Mathf.Min(_width, Mathf.Min(r.width, r.height) * 0.25f);
      var solid = color;
      var clear = new Color(solid.r, solid.g, solid.b, 0f);
      // Four trapezoids: opaque on the outer edge, transparent on the inner one.
      Band(vh, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - w, r.yMax - w), new Vector2(r.xMin + w, r.yMax - w), solid, clear);
      Band(vh, new Vector2(r.xMax, r.yMin), new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + w, r.yMin + w), new Vector2(r.xMax - w, r.yMin + w), solid, clear);
      Band(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMin + w, r.yMax - w), new Vector2(r.xMin + w, r.yMin + w), solid, clear);
      Band(vh, new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax - w, r.yMin + w), new Vector2(r.xMax - w, r.yMax - w), solid, clear);
    }

    private static void Band(VertexHelper vh, Vector2 o0, Vector2 o1, Vector2 i1, Vector2 i0, Color outer, Color inner)
    {
      var i = vh.currentVertCount;
      vh.AddVert(o0, outer, Vector2.zero);
      vh.AddVert(o1, outer, Vector2.zero);
      vh.AddVert(i1, inner, Vector2.zero);
      vh.AddVert(i0, inner, Vector2.zero);
      vh.AddTriangle(i, i + 1, i + 2);
      vh.AddTriangle(i, i + 2, i + 3);
    }
  }
}
