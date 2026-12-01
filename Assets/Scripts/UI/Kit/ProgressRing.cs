using UnityEngine;

namespace RehabLens.UI
{
  /// <summary>
  ///   A circular progress ring (track + clockwise fill from 12 o'clock) for the rep/hold target.
  ///   The fill eases towards <see cref="Value" /> so jumps animate; <see cref="SetImmediate" /> skips that.
  /// </summary>
  public class ProgressRing : VectorGraphic
  {
    [SerializeField] private float _thickness = 2.2f;
    [SerializeField] private Color _trackColor = new Color(1f, 1f, 1f, 0.18f);
    [SerializeField] private Color _fillColor = Color.white;
    [SerializeField] private float _easeSeconds = 0.25f;

    private float _target;
    private float _shown;

    public float Value
    {
      get => _target;
      set => _target = Mathf.Clamp01(value);
    }

    public Color FillColor
    {
      get => _fillColor;
      set
      {
        if (_fillColor != value)
        {
          _fillColor = value;
          SetVerticesDirty();
        }
      }
    }

    public Color TrackColor
    {
      get => _trackColor;
      set
      {
        _trackColor = value;
        SetVerticesDirty();
      }
    }

    /// <summary>Ring width on the 24-unit design grid.</summary>
    public float Thickness
    {
      get => _thickness;
      set
      {
        _thickness = value;
        SetVerticesDirty();
      }
    }

    public void SetImmediate(float value)
    {
      _target = _shown = Mathf.Clamp01(value);
      SetVerticesDirty();
    }

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    private void Update()
    {
      if (Mathf.Abs(_shown - _target) < 0.0005f)
      {
        return;
      }
      _shown = _easeSeconds <= 0f ? _target : Mathf.MoveTowards(_shown, _target, Time.unscaledDeltaTime / _easeSeconds);
      SetVerticesDirty();
    }

    protected override void Draw()
    {
      var radius = 12f - _thickness * 0.5f - 0.2f;
      Arc(12f, 12f, radius, 0f, 360f, _thickness, _trackColor);
      if (_shown > 0.001f)
      {
        // Clockwise from the top: visual angles 90 → 90 - 360·value.
        Arc(12f, 12f, radius, 90f - 360f * _shown, 90f, _thickness, _fillColor);
        // Rounded end caps.
        var start = Map(12f, 12f - radius);
        var a = (90f - 360f * _shown) * Mathf.Deg2Rad;
        var end = Map(12f, 12f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * Scale;
        DiscAt(start, _thickness * 0.5f * Scale, Tint(_fillColor));
        DiscAt(end, _thickness * 0.5f * Scale, Tint(_fillColor));
      }
    }
  }
}
