using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>
  ///   Picks the one person to track when MediaPipe returns several candidates: the largest
  ///   (closest) body, then stays locked on that person while they remain plausible, so a bystander
  ///   walking through the room can't steal tracking. Not thread-safe; the runner calls it under its
  ///   frame lock. No allocations.
  /// </summary>
  public sealed class PoseSelector
  {
    /// <summary>Max centre jump (fraction of image height) per selection to count as the same person.</summary>
    public float LockDistance = 0.2f;
    /// <summary>The locked person is kept while at least this fraction of the largest candidate's size.</summary>
    public float KeepLockedSizeRatio = 0.5f;
    public float VisibilityThreshold = 0.5f;
    public double LockTimeoutSeconds = 1.0;

    private bool _hasLock;
    private Vector2 _lockedCentre;
    private double _lastSeen;

    public void Reset() => _hasLock = false;

    /// <summary>Body size and centre in image-height units (x scaled by the aspect ratio).</summary>
    public bool Measure(Vector3[] landmarks, float[] visibility, float aspect, out float size, out Vector2 centre)
    {
      var min = new Vector2(float.MaxValue, float.MaxValue);
      var max = new Vector2(float.MinValue, float.MinValue);
      var count = 0;
      for (var i = 0; i < PoseLandmarks.Count; i++)
      {
        if (visibility[i] < VisibilityThreshold)
        {
          continue;
        }
        var p = landmarks[i];
        var q = new Vector2(p.x * aspect, p.y);
        min = Vector2.Min(min, q);
        max = Vector2.Max(max, q);
        count++;
      }
      if (count < 4)
      {
        size = 0f;
        centre = Vector2.zero;
        return false;
      }
      var extent = max - min;
      size = Mathf.Max(extent.x, extent.y);
      centre = (min + max) * 0.5f;
      return true;
    }

    /// <summary>
    ///   Chooses among candidates given their measured size/centre (invalid ones have size 0).
    ///   Returns the index to use, or -1 if none is usable.
    /// </summary>
    public int Select(float[] sizes, Vector2[] centres, int count, double time)
    {
      var largest = -1;
      for (var i = 0; i < count; i++)
      {
        if (sizes[i] > 0f && (largest < 0 || sizes[i] > sizes[largest]))
        {
          largest = i;
        }
      }
      if (largest < 0)
      {
        if (time - _lastSeen > LockTimeoutSeconds)
        {
          _hasLock = false;
        }
        return -1;
      }

      var chosen = largest;
      if (_hasLock && time - _lastSeen <= LockTimeoutSeconds)
      {
        var nearest = -1;
        var nearestDistance = float.MaxValue;
        for (var i = 0; i < count; i++)
        {
          if (sizes[i] <= 0f)
          {
            continue;
          }
          var d = Vector2.Distance(centres[i], _lockedCentre);
          if (d < nearestDistance)
          {
            nearestDistance = d;
            nearest = i;
          }
        }
        if (nearest >= 0 && nearestDistance <= LockDistance && sizes[nearest] >= KeepLockedSizeRatio * sizes[largest])
        {
          chosen = nearest;
        }
      }

      _hasLock = true;
      _lockedCentre = centres[chosen];
      _lastSeen = time;
      return chosen;
    }
  }
}
