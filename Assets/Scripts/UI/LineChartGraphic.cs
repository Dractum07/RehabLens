using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   Line through values (0-100) in order, e.g. form % across sessions. Full mode draws gridlines
  ///   and a dashed 80% target, with the last point highlighted; sparkline mode is just the line
  ///   (for history cards).
  /// </summary>
  [RequireComponent(typeof(CanvasRenderer))]
  public class LineChartGraphic : MaskableGraphic
  {
    [SerializeField] private float _lineWidth = 6f;
    [SerializeField] private float _pointRadius = 11f;
    [SerializeField] private bool _sparkline;
    [SerializeField] private float _target = 80f;

    private readonly List<float> _values = new List<float>();

    public bool Sparkline
    {
      get => _sparkline;
      set
      {
        _sparkline = value;
        SetVerticesDirty();
      }
    }

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    public void SetValues(IEnumerable<float> values)
    {
      _values.Clear();
      if (values != null)
      {
        _values.AddRange(values);
      }
      SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
      vh.Clear();
      var t = Theme.Current;
      var r = rectTransform.rect;
      var lineWidth = _sparkline ? Mathf.Max(3f, _lineWidth * 0.6f) : _lineWidth;
      var pointRadius = _sparkline ? lineWidth : _pointRadius;
      if (!_sparkline)
      {
        var grid = Theme.WithAlpha(t.text, 0.12f);
        AddLine(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), 2f, Theme.WithAlpha(t.text, 0.35f));
        AddLine(vh, new Vector2(r.xMin, r.center.y), new Vector2(r.xMax, r.center.y), 2f, grid);
        AddLine(vh, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), 2f, grid);
        var y = r.yMin + r.height * Mathf.Clamp01(_target / 100f);
        var dash = Mathf.Max(8f, r.width / 60f);
        for (var x = r.xMin; x < r.xMax; x += dash * 2f)
        {
          AddLine(vh, new Vector2(x, y), new Vector2(Mathf.Min(x + dash, r.xMax), y), 3f, Theme.WithAlpha(t.text, 0.6f));
        }
      }
      if (_values.Count == 0)
      {
        return;
      }
      Vector2 Point(int i)
      {
        var x = _values.Count == 1 ? r.center.x : r.xMin + pointRadius + (r.width - 2f * pointRadius) * i / (_values.Count - 1);
        // Full charts map 0-100 to the gridlines exactly (so axis labels line up); sparklines keep dots inside.
        var inset = _sparkline ? pointRadius : 0f;
        return new Vector2(x, r.yMin + inset + (r.height - 2f * inset) * Mathf.Clamp(_values[i], 0f, 100f) / 100f);
      }
      var lineColor = _sparkline ? Theme.WithAlpha(t.primary, 0.9f) : t.primary;
      for (var i = 1; i < _values.Count; i++)
      {
        AddLine(vh, Point(i - 1), Point(i), lineWidth, lineColor);
      }
      for (var i = 0; i < _values.Count; i++)
      {
        var last = i == _values.Count - 1;
        if (_sparkline && !last)
        {
          continue;
        }
        AddDisc(vh, Point(i), last ? pointRadius * 1.4f : pointRadius, t.ForForm(_values[i]));
      }
    }

    private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
    {
      var d = b - a;
      if (d.sqrMagnitude < 1e-4f)
      {
        return;
      }
      var n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
      var i = vh.currentVertCount;
      vh.AddVert(a - n, c, Vector2.zero);
      vh.AddVert(a + n, c, Vector2.zero);
      vh.AddVert(b + n, c, Vector2.zero);
      vh.AddVert(b - n, c, Vector2.zero);
      vh.AddTriangle(i, i + 1, i + 2);
      vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color c)
    {
      const int segments = 16;
      var start = vh.currentVertCount;
      vh.AddVert(center, c, Vector2.zero);
      for (var k = 0; k <= segments; k++)
      {
        var angle = k * Mathf.PI * 2f / segments;
        vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, c, Vector2.zero);
        if (k > 0)
        {
          vh.AddTriangle(start, start + k, start + k + 1);
        }
      }
    }
  }
}
