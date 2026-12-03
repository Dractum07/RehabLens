using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   Base for graphics drawn from simple vector primitives (strokes, arcs, discs) straight into
  ///   the UI mesh: crisp at any size, tinted by <see cref="Graphic.color" /> plus per-primitive
  ///   colours, and no textures. Subclasses draw in a 24×24 design box centred in the rect
  ///   (<see cref="Map" />), like an icon font.
  /// </summary>
  [RequireComponent(typeof(CanvasRenderer))]
  public abstract class VectorGraphic : MaskableGraphic
  {
    private const float Design = 24f;
    private Vector2 _origin;
    private float _scale;

    protected VertexHelper Vh { get; private set; }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
      vh.Clear();
      var r = rectTransform.rect;
      _scale = Mathf.Min(r.width, r.height) / Design;
      _origin = r.center - new Vector2(Design, Design) * (0.5f * _scale);
      Vh = vh;
      Draw();
      Vh = null;
    }

    protected abstract void Draw();

    protected Vector2 Map(float x, float y) => _origin + new Vector2(x, Design - y) * _scale;

    protected float Scale => _scale;

    protected Color Tint(Color c) => c * color;

    protected void Line(float x0, float y0, float x1, float y1, float width, Color? c = null)
      => Segment(Map(x0, y0), Map(x1, y1), width * _scale, Tint(c ?? Color.white), true);

    protected void Polyline(Color? c, float width, params float[] xy)
    {
      for (var i = 2; i + 1 < xy.Length; i += 2)
      {
        Line(xy[i - 2], xy[i - 1], xy[i], xy[i + 1], width, c);
      }
    }

    protected void Disc(float x, float y, float radius, Color? c = null) => DiscAt(Map(x, y), radius * _scale, Tint(c ?? Color.white));

    /// <summary>Arc from <paramref name="fromDeg" /> to <paramref name="toDeg" />, as seen on screen: 0 = right, 90 = up, counter-clockwise. Design coordinates have y down.</summary>
    protected void Arc(float x, float y, float radius, float fromDeg, float toDeg, float width, Color? c = null)
      => ArcAt(Map(x, y), radius * _scale, fromDeg, toDeg, width * _scale, Tint(c ?? Color.white));

    protected void Ring(float x, float y, float radius, float width, Color? c = null) => Arc(x, y, radius, 0f, 360f, width, c);

    protected void Triangle(float x0, float y0, float x1, float y1, float x2, float y2, Color? c = null)
    {
      var col = Tint(c ?? Color.white);
      var i = Vh.currentVertCount;
      Vh.AddVert(Map(x0, y0), col, Vector2.zero);
      Vh.AddVert(Map(x1, y1), col, Vector2.zero);
      Vh.AddVert(Map(x2, y2), col, Vector2.zero);
      Vh.AddTriangle(i, i + 1, i + 2);
    }

    protected void Rect(float x0, float y0, float x1, float y1, Color? c = null)
    {
      Triangle(x0, y0, x1, y0, x1, y1, c);
      Triangle(x0, y0, x1, y1, x0, y1, c);
    }

    // Primitives in canvas units -----------------------------------------------------------

    protected void Segment(Vector2 a, Vector2 b, float width, Color c, bool roundCaps)
    {
      var d = b - a;
      if (d.sqrMagnitude < 1e-6f)
      {
        if (roundCaps)
        {
          DiscAt(a, width * 0.5f, c);
        }
        return;
      }
      var n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
      var i = Vh.currentVertCount;
      Vh.AddVert(a - n, c, Vector2.zero);
      Vh.AddVert(a + n, c, Vector2.zero);
      Vh.AddVert(b + n, c, Vector2.zero);
      Vh.AddVert(b - n, c, Vector2.zero);
      Vh.AddTriangle(i, i + 1, i + 2);
      Vh.AddTriangle(i, i + 2, i + 3);
      if (roundCaps)
      {
        DiscAt(a, width * 0.5f, c);
        DiscAt(b, width * 0.5f, c);
      }
    }

    protected void DiscAt(Vector2 center, float radius, Color c)
    {
      var segments = Mathf.Clamp(Mathf.CeilToInt(radius * 0.8f), 8, 48);
      var start = Vh.currentVertCount;
      Vh.AddVert(center, c, Vector2.zero);
      for (var k = 0; k <= segments; k++)
      {
        var angle = k * Mathf.PI * 2f / segments;
        Vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, c, Vector2.zero);
        if (k > 0)
        {
          Vh.AddTriangle(start, start + k, start + k + 1);
        }
      }
    }

    /// <summary>Angles in degrees, 0 = +x, counter-clockwise (canvas space, y up).</summary>
    protected void ArcAt(Vector2 center, float radius, float fromDeg, float toDeg, float width, Color c)
    {
      var sweep = toDeg - fromDeg;
      if (Mathf.Abs(sweep) < 0.01f)
      {
        return;
      }
      var segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(sweep) / 360f * Mathf.Max(24f, radius * 0.6f)), 4, 128);
      var inner = Mathf.Max(0f, radius - width * 0.5f);
      var outer = radius + width * 0.5f;
      var start = Vh.currentVertCount;
      for (var k = 0; k <= segments; k++)
      {
        var a = (fromDeg + sweep * k / segments) * Mathf.Deg2Rad;
        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vh.AddVert(center + dir * inner, c, Vector2.zero);
        Vh.AddVert(center + dir * outer, c, Vector2.zero);
        if (k > 0)
        {
          var i = start + k * 2;
          Vh.AddTriangle(i - 2, i - 1, i + 1);
          Vh.AddTriangle(i - 2, i + 1, i);
        }
      }
    }
  }
}
