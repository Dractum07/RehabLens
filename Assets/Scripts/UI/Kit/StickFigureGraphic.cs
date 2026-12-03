using System.Collections.Generic;
using UnityEngine;

namespace RehabLens.UI
{
  /// <summary>
  ///   Exercise pictogram: a stick figure in the exercise's start and end positions. Static (start
  ///   position, for cards) or animated between the two (the "How to" illustration). Poses are 11
  ///   points on the 24-unit grid: head, shoulder, near elbow/wrist, far elbow/wrist, hip, near
  ///   knee/ankle, far knee/ankle. Far limbs are drawn dimmer.
  /// </summary>
  public class StickFigureGraphic : VectorGraphic
  {
    private struct Poses
    {
      public float[] A;
      public float[] B;
      public bool Floor;
      public bool Alternate;
    }

    private static readonly float[] Standing = { 12f, 3.4f, 12f, 7.2f, 12.6f, 11f, 13f, 14.4f, 11.4f, 11f, 11f, 14.4f, 12f, 13.6f, 12.4f, 18f, 12.2f, 22.4f, 11.6f, 18f, 11.8f, 22.4f };

    private static readonly Dictionary<string, Poses> ById = new Dictionary<string, Poses>
    {
      ["squat"] = new Poses
      {
        A = new[] { 11f, 3.4f, 11f, 7.2f, 14f, 8f, 17.5f, 8f, 13.5f, 8.2f, 17f, 8.2f, 11f, 13.6f, 11.4f, 18f, 11.2f, 22.4f, 10.8f, 18f, 10.8f, 22.4f },
        B = new[] { 10.6f, 8.6f, 10.8f, 12.2f, 14f, 12.6f, 17.6f, 12.4f, 13.6f, 12.8f, 17.2f, 12.6f, 8f, 17f, 13f, 17.4f, 11.6f, 22.4f, 12.6f, 17.6f, 11.2f, 22.4f },
        Floor = true,
      },
      ["pushup"] = new Poses
      {
        A = new[] { 19.8f, 9.2f, 17.2f, 11.4f, 17.4f, 15.8f, 17.6f, 20.2f, 16.8f, 15.8f, 17f, 20.2f, 10.2f, 13.2f, 6.4f, 14.8f, 2.6f, 16.6f, 6.4f, 15f, 2.6f, 16.8f },
        B = new[] { 20.2f, 14.6f, 17.4f, 16.4f, 14.6f, 17.4f, 17.6f, 20.2f, 14.2f, 17.6f, 17f, 20.2f, 10.2f, 17.4f, 6.4f, 18.6f, 2.6f, 19.6f, 6.4f, 18.8f, 2.6f, 19.8f },
        Floor = true,
      },
      ["lunge"] = new Poses
      {
        A = Standing,
        B = new[] { 12f, 6.4f, 12f, 10.2f, 12.6f, 14f, 13f, 17f, 11.4f, 14f, 11f, 17f, 12f, 16.4f, 16.4f, 17f, 16.6f, 22.4f, 8.6f, 21.4f, 5f, 22.4f },
        Floor = true,
      },
      ["plank"] = new Poses
      {
        A = new[] { 19.8f, 13.6f, 17f, 15.2f, 17f, 20.4f, 20.6f, 20.4f, 16.4f, 20.4f, 20f, 20.4f, 10f, 16.2f, 6.2f, 17.6f, 2.4f, 19.2f, 6.2f, 17.8f, 2.4f, 19.4f },
        B = new[] { 19.8f, 13.4f, 17f, 15f, 17f, 20.4f, 20.6f, 20.4f, 16.4f, 20.4f, 20f, 20.4f, 10f, 16f, 6.2f, 17.5f, 2.4f, 19.2f, 6.2f, 17.7f, 2.4f, 19.4f },
        Floor = true,
      },
      ["bicep_curl"] = new Poses
      {
        A = Standing,
        B = new[] { 12f, 3.4f, 12f, 7.2f, 12.4f, 11f, 15.2f, 8.2f, 11.4f, 11f, 14.2f, 8.4f, 12f, 13.6f, 12.4f, 18f, 12.2f, 22.4f, 11.6f, 18f, 11.8f, 22.4f },
        Floor = true,
      },
      ["shoulder_press"] = new Poses
      {
        A = new[] { 12f, 3.4f, 12f, 7.2f, 16.4f, 7.8f, 16.4f, 3.6f, 7.6f, 7.8f, 7.6f, 3.6f, 12f, 13.6f, 13.6f, 18f, 14f, 22.4f, 10.4f, 18f, 10f, 22.4f },
        B = new[] { 12f, 3.4f, 12f, 7.2f, 15f, 3.4f, 15.6f, -0.4f, 9f, 3.4f, 8.4f, -0.4f, 12f, 13.6f, 13.6f, 18f, 14f, 22.4f, 10.4f, 18f, 10f, 22.4f },
        Floor = true,
      },
      ["jumping_jack"] = new Poses
      {
        A = new[] { 12f, 3.4f, 12f, 7.2f, 13.6f, 10.8f, 14.4f, 14.2f, 10.4f, 10.8f, 9.6f, 14.2f, 12f, 13.6f, 12.8f, 18f, 13f, 22.4f, 11.2f, 18f, 11f, 22.4f },
        B = new[] { 12f, 3.4f, 12f, 7.2f, 16f, 4.6f, 18.4f, 1.4f, 8f, 4.6f, 5.6f, 1.4f, 12f, 13.6f, 15f, 18f, 17.4f, 22.4f, 9f, 18f, 6.6f, 22.4f },
        Floor = true,
      },
      ["situp"] = new Poses
      {
        A = new[] { 3f, 19.4f, 6.6f, 19.6f, 4.4f, 18.4f, 2.6f, 17.6f, 4.4f, 18.6f, 2.6f, 17.8f, 12.4f, 19.6f, 16.4f, 14.6f, 20.6f, 20.6f, 16.2f, 14.8f, 20.4f, 20.6f },
        B = new[] { 10.4f, 9.4f, 11f, 12.8f, 13.4f, 13.6f, 15.6f, 13f, 13.2f, 13.8f, 15.4f, 13.2f, 12.4f, 19.6f, 16.4f, 14.6f, 20.6f, 20.6f, 16.2f, 14.8f, 20.4f, 20.6f },
        Floor = true,
      },
      ["mountain_climber"] = new Poses
      {
        A = new[] { 19.8f, 9.2f, 17.2f, 11.4f, 17.4f, 15.8f, 17.6f, 20.2f, 16.8f, 15.8f, 17f, 20.2f, 10.2f, 13.2f, 14.6f, 16.6f, 12.4f, 19.6f, 6.4f, 15f, 2.6f, 16.8f },
        B = new[] { 19.8f, 9.2f, 17.2f, 11.4f, 17.4f, 15.8f, 17.6f, 20.2f, 16.8f, 15.8f, 17f, 20.2f, 10.2f, 13.2f, 6.4f, 14.8f, 2.6f, 16.6f, 14.4f, 16.8f, 12.2f, 19.8f },
        Floor = true,
      },
      ["high_knees"] = new Poses
      {
        A = new[] { 12f, 3.4f, 12f, 7.2f, 14.6f, 9.6f, 15.6f, 7f, 9.8f, 10.6f, 9f, 13.6f, 12f, 13.6f, 16f, 13.8f, 15.6f, 18f, 11.8f, 18f, 12f, 22.4f },
        B = new[] { 12f, 3.4f, 12f, 7.2f, 14.2f, 10.6f, 15f, 13.6f, 9.4f, 9.6f, 8.4f, 7f, 12f, 13.6f, 12.2f, 18f, 12.2f, 22.4f, 15.8f, 13.8f, 15.4f, 18f },
        Floor = true,
      },
    };

    [SerializeField] private string _exerciseId = "";
    [SerializeField] private bool _animated;
    [SerializeField] private float _cycleSeconds = 2.4f;
    [SerializeField] private float _stroke = 1.6f;
    [SerializeField] private Color _floorColor = new Color(1f, 1f, 1f, 0.25f);

    private float _t;
    private readonly float[] _pose = new float[22];

    public string ExerciseId
    {
      get => _exerciseId;
      set
      {
        _exerciseId = value ?? "";
        SetVerticesDirty();
      }
    }

    public bool Animated
    {
      get => _animated;
      set => _animated = value;
    }

    /// <summary>0 = start position, 1 = end position; set directly when not animated.</summary>
    public float Phase
    {
      get => _t;
      set
      {
        _t = Mathf.Clamp01(value);
        SetVerticesDirty();
      }
    }

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    private void Update()
    {
      if (!_animated)
      {
        return;
      }
      // Ease in and out of each position, with a short pause at both ends.
      var cycle = Mathf.Repeat(Time.unscaledTime / Mathf.Max(0.5f, _cycleSeconds), 1f);
      var tri = cycle < 0.5f ? cycle * 2f : 2f - cycle * 2f;
      tri = Mathf.Clamp01((tri - 0.12f) / 0.76f);
      _t = tri * tri * (3f - 2f * tri);
      SetVerticesDirty();
    }

    protected override void Draw()
    {
      var poses = ById.TryGetValue(_exerciseId, out var p) ? p : new Poses { A = Standing, B = Standing, Floor = true };
      for (var i = 0; i < _pose.Length; i++)
      {
        _pose[i] = Mathf.Lerp(poses.A[i], poses.B[i], _t);
      }
      float X(int k) => _pose[k * 2];
      float Y(int k) => _pose[k * 2 + 1];
      var w = _stroke;
      var far = new Color(1f, 1f, 1f, 0.5f);

      if (poses.Floor)
      {
        Line(1f, 23.2f, 23f, 23.2f, 0.8f, _floorColor);
      }
      // Far limbs first, so the near ones draw over them.
      Polyline(far, w, X(1), Y(1), X(4), Y(4), X(5), Y(5));
      Polyline(far, w, X(6), Y(6), X(9), Y(9), X(10), Y(10));
      Line(X(0), Y(0), X(1), Y(1), w);
      Line(X(1), Y(1), X(6), Y(6), w * 1.15f);
      Polyline(null, w, X(1), Y(1), X(2), Y(2), X(3), Y(3));
      Polyline(null, w, X(6), Y(6), X(7), Y(7), X(8), Y(8));
      Disc(X(0), Y(0), 2.2f);
    }
  }
}
