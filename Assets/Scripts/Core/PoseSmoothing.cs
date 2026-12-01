using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>
  ///   One Euro filter (Casiez et al., CHI 2012): a low-pass filter whose cutoff rises with speed,
  ///   so a still joint is heavily smoothed (no jitter) while a fast-moving one is barely delayed
  ///   (no visible lag). cutoff = minCutoff + beta * |speed|.
  /// </summary>
  public struct OneEuroFilter
  {
    private float _x;
    private float _dx;
    private double _t;
    private bool _initialised;

    public float Filter(float value, double time, float minCutoff, float beta, float derivativeCutoff)
    {
      if (!_initialised)
      {
        _initialised = true;
        _x = value;
        _dx = 0f;
        _t = time;
        return value;
      }
      var dt = (float)(time - _t);
      if (dt <= 1e-5f)
      {
        return _x;
      }
      _t = time;
      var dxRaw = (value - _x) / dt;
      _dx += Alpha(derivativeCutoff, dt) * (dxRaw - _dx);
      var cutoff = minCutoff + beta * Mathf.Abs(_dx);
      _x += Alpha(cutoff, dt) * (value - _x);
      return _x;
    }

    public void Reset() => _initialised = false;

    private static float Alpha(float cutoff, float dt)
    {
      var tau = 1f / (2f * Mathf.PI * cutoff);
      return 1f / (1f + tau / dt);
    }
  }

  /// <summary>
  ///   Per-landmark One Euro smoothing of a <see cref="PoseFrame" />, in place: image coordinates
  ///   (for the overlay) and world coordinates (for the angles). No allocations per frame. A
  ///   landmark's filters restart after a tracking gap or when it comes back into view, so a
  ///   re-acquired joint snaps to its new position instead of gliding there.
  /// </summary>
  public sealed class PoseSmoother
  {
    private const double ResetGapSeconds = 0.5;

    private readonly OneEuroFilter[] _image = new OneEuroFilter[PoseLandmarks.Count * 3];
    private readonly OneEuroFilter[] _world = new OneEuroFilter[PoseLandmarks.Count * 3];
    private readonly bool[] _wasVisible = new bool[PoseLandmarks.Count];
    private double _lastTime = double.NegativeInfinity;

    /// <summary>Hz. Lower = smoother when still.</summary>
    public float MinCutoff = 1.2f;
    /// <summary>Speed coefficient. Higher = less lag on fast movement.</summary>
    public float Beta = 1.5f;
    public float DerivativeCutoff = 1f;
    public float VisibilityThreshold = 0.5f;

    public void Reset()
    {
      for (var i = 0; i < _image.Length; i++)
      {
        _image[i].Reset();
        _world[i].Reset();
      }
      for (var i = 0; i < _wasVisible.Length; i++)
      {
        _wasVisible[i] = false;
      }
      _lastTime = double.NegativeInfinity;
    }

    public void Apply(PoseFrame frame)
    {
      if (!frame.HasPose)
      {
        return;
      }
      if (frame.Timestamp - _lastTime > ResetGapSeconds || frame.Timestamp < _lastTime)
      {
        Reset();
      }
      _lastTime = frame.Timestamp;

      // Image coordinates are normalized to the image's width/height; scale them to image-height
      // units first so x and y are filtered at the same speed scale.
      var aspect = frame.ImageHeight > 0 ? (float)frame.ImageWidth / frame.ImageHeight : 1f;
      var t = frame.Timestamp;
      for (var i = 0; i < PoseLandmarks.Count; i++)
      {
        var visible = frame.Visibility[i] >= VisibilityThreshold;
        if (visible && !_wasVisible[i])
        {
          for (var k = 0; k < 3; k++)
          {
            _image[(i * 3) + k].Reset();
            _world[(i * 3) + k].Reset();
          }
        }
        _wasVisible[i] = visible;

        var p = frame.Image[i];
        p.x = _image[i * 3].Filter(p.x * aspect, t, MinCutoff, Beta, DerivativeCutoff) / aspect;
        p.y = _image[(i * 3) + 1].Filter(p.y, t, MinCutoff, Beta, DerivativeCutoff);
        p.z = _image[(i * 3) + 2].Filter(p.z, t, MinCutoff, Beta, DerivativeCutoff);
        frame.Image[i] = p;

        var w = frame.World[i];
        w.x = _world[i * 3].Filter(w.x, t, MinCutoff, Beta, DerivativeCutoff);
        w.y = _world[(i * 3) + 1].Filter(w.y, t, MinCutoff, Beta, DerivativeCutoff);
        w.z = _world[(i * 3) + 2].Filter(w.z, t, MinCutoff, Beta, DerivativeCutoff);
        frame.World[i] = w;
      }
    }
  }
}
