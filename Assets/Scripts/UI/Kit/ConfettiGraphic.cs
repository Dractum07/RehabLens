using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>Short confetti burst for a completed set or personal best; drawn as one mesh, no particles system.</summary>
  [RequireComponent(typeof(CanvasRenderer))]
  public class ConfettiGraphic : MaskableGraphic
  {
    private struct Piece
    {
      public Vector2 Position;
      public Vector2 Velocity;
      public float Angle;
      public float Spin;
      public Color Color;
      public float Size;
    }

    private readonly List<Piece> _pieces = new List<Piece>();
    private float _startedAt = float.NegativeInfinity;
    private const float Lifetime = 2.2f;

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    public void Burst(int count = 90)
    {
      if (!Application.isPlaying || UiAnimator.ReduceMotion)
      {
        return;
      }
      var t = Theme.Current;
      var palette = new[] { t.primary, t.good, t.warn, t.bad, Color.white };
      var r = rectTransform.rect;
      _pieces.Clear();
      var random = new System.Random();
      for (var i = 0; i < count; i++)
      {
        float Rand() => (float)random.NextDouble();
        _pieces.Add(new Piece
        {
          Position = new Vector2(r.center.x + (Rand() - 0.5f) * r.width * 0.3f, r.yMax - r.height * 0.25f),
          Velocity = new Vector2((Rand() - 0.5f) * r.width * 1.1f, r.height * (0.25f + Rand() * 0.45f)),
          Angle = Rand() * 360f,
          Spin = (Rand() - 0.5f) * 720f,
          Color = palette[i % palette.Length],
          Size = t.Dp(5f + Rand() * 5f),
        });
      }
      _startedAt = Time.unscaledTime;
    }

    private void Update()
    {
      var age = Time.unscaledTime - _startedAt;
      if (_pieces.Count == 0)
      {
        return;
      }
      if (age > Lifetime)
      {
        _pieces.Clear();
        SetVerticesDirty();
        return;
      }
      var dt = Time.unscaledDeltaTime;
      var gravity = rectTransform.rect.height * 0.9f;
      for (var i = 0; i < _pieces.Count; i++)
      {
        var p = _pieces[i];
        p.Velocity.y -= gravity * dt;
        p.Velocity *= 1f - 0.6f * dt;
        p.Position += p.Velocity * dt;
        p.Angle += p.Spin * dt;
        _pieces[i] = p;
      }
      SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
      vh.Clear();
      var age = Time.unscaledTime - _startedAt;
      var alpha = Mathf.Clamp01((Lifetime - age) / 0.5f);
      foreach (var p in _pieces)
      {
        var c = new Color(p.Color.r, p.Color.g, p.Color.b, alpha);
        var a = p.Angle * Mathf.Deg2Rad;
        var ax = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.Size;
        var ay = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (p.Size * 0.45f);
        var i = vh.currentVertCount;
        vh.AddVert(p.Position - ax - ay, c, Vector2.zero);
        vh.AddVert(p.Position - ax + ay, c, Vector2.zero);
        vh.AddVert(p.Position + ax + ay, c, Vector2.zero);
        vh.AddVert(p.Position + ax - ay, c, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
      }
    }
  }
}
