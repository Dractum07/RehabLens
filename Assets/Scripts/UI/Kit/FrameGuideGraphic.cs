using UnityEngine;

namespace RehabLens.UI
{
  /// <summary>
  ///   The "stand here" guide while getting ready: four corner brackets marking where the body
  ///   should fill the frame, around a faint body outline. Amber until framing is right, then green.
  /// </summary>
  public class FrameGuideGraphic : VectorGraphic
  {
    [SerializeField] private float _strokeDp = 4f;
    [SerializeField] private float _cornerFraction = 0.12f;
    [SerializeField] private bool _lying;

    public bool Lying
    {
      get => _lying;
      set
      {
        _lying = value;
        SetVerticesDirty();
      }
    }

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    protected override void Draw()
    {
      var r = rectTransform.rect;
      var w = Theme.Current.Dp(_strokeDp);
      var c = color;
      var len = Mathf.Min(r.width, r.height) * _cornerFraction * 2f;
      // Corners.
      Segment(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin + len, r.yMax), w, c, true);
      Segment(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - len), w, c, true);
      Segment(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - len, r.yMax), w, c, true);
      Segment(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMax - len), w, c, true);
      Segment(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + len, r.yMin), w, c, true);
      Segment(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMin + len), w, c, true);
      Segment(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax - len, r.yMin), w, c, true);
      Segment(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + len), w, c, true);

      // Faint body outline: head, torso, legs (or a lying figure), so it's obvious what goes in the frame.
      var faint = new Color(c.r, c.g, c.b, c.a * 0.35f);
      var lw = w * 0.8f;
      if (_lying)
      {
        var y = r.yMin + r.height * 0.42f;
        var x0 = r.xMin + r.width * 0.12f;
        var x1 = r.xMax - r.width * 0.12f;
        ArcAt(new Vector2(x1 - r.width * 0.04f, y + r.height * 0.05f), r.height * 0.06f, 0f, 360f, lw, faint);
        Segment(new Vector2(x1 - r.width * 0.12f, y), new Vector2(x0 + r.width * 0.3f, y), lw, faint, true);
        Segment(new Vector2(x0 + r.width * 0.3f, y), new Vector2(x0, y - r.height * 0.02f), lw, faint, true);
        return;
      }
      var cx = r.center.x;
      var head = r.yMax - r.height * 0.1f;
      var headR = r.height * 0.055f;
      ArcAt(new Vector2(cx, head), headR, 0f, 360f, lw, faint);
      var neck = head - headR;
      var hip = r.yMin + r.height * 0.5f;
      var shoulder = neck - r.height * 0.04f;
      var sw = r.width * 0.2f;
      Segment(new Vector2(cx, neck), new Vector2(cx, hip), lw, faint, true);
      Segment(new Vector2(cx - sw, shoulder), new Vector2(cx + sw, shoulder), lw, faint, true);
      Segment(new Vector2(cx - sw, shoulder), new Vector2(cx - sw * 1.2f, hip - r.height * 0.02f), lw, faint, true);
      Segment(new Vector2(cx + sw, shoulder), new Vector2(cx + sw * 1.2f, hip - r.height * 0.02f), lw, faint, true);
      Segment(new Vector2(cx, hip), new Vector2(cx - sw * 0.6f, r.yMin + r.height * 0.06f), lw, faint, true);
      Segment(new Vector2(cx, hip), new Vector2(cx + sw * 0.6f, r.yMin + r.height * 0.06f), lw, faint, true);
    }
  }
}
