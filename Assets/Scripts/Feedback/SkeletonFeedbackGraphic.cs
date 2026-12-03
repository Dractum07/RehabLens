using System.Collections.Generic;
using Mediapipe.Unity;
using Mediapipe.Unity.CoordinateSystem;
using RehabLens.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.Feedback
{
  /// <summary>
  ///   The live skeleton: thin anatomical bones and small joint dots drawn as one UI mesh.
  ///   - Placement: it's a stretched child of the MediaPipe Screen RawImage, so it shares that
  ///     image's exact rect, rotation, mirroring (front camera) and fill-crop scaling. Normalized
  ///     landmarks map straight onto the displayed camera image at any aspect ratio.
  ///   - Style: line and dot sizes are set in screen pixels (about 3.5 px lines and 6 px dots at
  ///     1080 px width, scaled with the screen) and converted to local units each rebuild.
  ///   - Landmarks below 0.5 visibility are hidden and fade in up to 0.7, so occluded joints don't
  ///     draw as scattered dots.
  ///   - Colour: neutral white, measured limbs green while the exercise is being assessed, and
  ///     red for the joints/bones involved in an active form fault.
  ///   Also projects landmarks into upright screen space (<see cref="ProjectToScreen" />) for the
  ///   gravity-relative metrics and the framing check.
  /// </summary>
  [RequireComponent(typeof(CanvasRenderer))]
  public class SkeletonFeedbackGraphic : MaskableGraphic
  {
    [SerializeField] private float _lineWidthPx = 3.5f;
    [SerializeField] private float _jointDiameterPx = 6f;
    [SerializeField] private float _referenceScreenWidth = 1080f;
    [SerializeField] private Color _neutralColor = new Color(1f, 1f, 1f, 0.85f);
    [SerializeField] private Color _goodColor = new Color(0.30f, 0.95f, 0.50f, 1f);
    [SerializeField] private Color _badColor = new Color(1f, 0.27f, 0.27f, 1f);
    [SerializeField] private float _hideBelowVisibility = 0.5f;
    [SerializeField] private float _fullAtVisibility = 0.7f;

    private const int CircleSegments = 10;

    // BlazePose body connections (face and fingers left out; wrist→index stands in for the hand).
    private static readonly int[,] Bones =
    {
      { 11, 12 }, { 11, 13 }, { 13, 15 }, { 15, 19 }, { 12, 14 }, { 14, 16 }, { 16, 20 },
      { 11, 23 }, { 12, 24 }, { 23, 24 },
      { 23, 25 }, { 25, 27 }, { 27, 29 }, { 29, 31 }, { 27, 31 },
      { 24, 26 }, { 26, 28 }, { 28, 30 }, { 30, 32 }, { 28, 32 },
    };
    private static readonly int[] JointDots = { 0, 11, 12, 13, 14, 15, 16, 23, 24, 25, 26, 27, 28 };

    private readonly PoseFrame _frame = new PoseFrame();
    private readonly bool[] _tracked = new bool[PoseLandmarks.Count];
    private readonly bool[] _bad = new bool[PoseLandmarks.Count];
    private readonly Vector2[] _local = new Vector2[PoseLandmarks.Count];
    private bool _show;
    private bool _assessing;

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    /// <summary>Marks the joints this exercise measures (drawn green while assessing); null clears.</summary>
    public void SetExercise(ExerciseDefinition exercise)
    {
      System.Array.Clear(_tracked, 0, _tracked.Length);
      if (exercise != null)
      {
        foreach (var (a, b) in exercise.Segments)
        {
          _tracked[(int)a] = true;
          _tracked[(int)b] = true;
        }
      }
      SetVerticesDirty();
    }

    /// <param name="assessing">False draws everything neutral (getting ready, out of position).</param>
    public void Show(PoseFrame frame, IReadOnlyCollection<PoseLandmark> badJoints, bool assessing)
    {
      _show = frame != null && frame.HasPose;
      if (_show)
      {
        _frame.CopyFrom(frame);
      }
      _assessing = assessing;
      System.Array.Clear(_bad, 0, _bad.Length);
      if (badJoints != null)
      {
        foreach (var joint in badJoints)
        {
          _bad[(int)joint] = true;
        }
      }
      SetVerticesDirty();
    }

    public void Hide()
    {
      if (_show)
      {
        _show = false;
        SetVerticesDirty();
      }
    }

    /// <summary>
    ///   Fills frame.Screen with each landmark's on-screen pixel position (y up) and sets
    ///   HasScreen. The MediaPipe Screen is rotated so the camera image appears upright, so these
    ///   positions are upright too (the app runs in portrait with the phone propped upright).
    /// </summary>
    public void ProjectToScreen(PoseFrame frame)
    {
      if (frame == null)
      {
        return;
      }
      frame.HasScreen = false;
      if (!frame.HasPose || canvas == null)
      {
        return;
      }
      var cam = EventCamera();
      var rect = rectTransform.rect;
      for (var i = 0; i < PoseLandmarks.Count; i++)
      {
        var local = ToLocal(rect, frame.Image[i]);
        frame.Screen[i] = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.TransformPoint(local));
      }
      frame.HasScreen = true;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
      vh.Clear();
      if (!_show)
      {
        return;
      }

      var rect = rectTransform.rect;
      for (var i = 0; i < PoseLandmarks.Count; i++)
      {
        _local[i] = ToLocal(rect, _frame.Image[i]);
      }

      var screenScale = Mathf.Min(UnityEngine.Screen.width, UnityEngine.Screen.height) / _referenceScreenWidth;
      var unitsPerPixel = LocalUnitsPerScreenPixel();
      var halfLine = 0.5f * _lineWidthPx * screenScale * unitsPerPixel;
      var radius = 0.5f * _jointDiameterPx * screenScale * unitsPerPixel;

      for (var k = 0; k < Bones.GetLength(0); k++)
      {
        int a = Bones[k, 0], b = Bones[k, 1];
        var alpha = Mathf.Min(Alpha(a), Alpha(b));
        if (alpha <= 0f)
        {
          continue;
        }
        var color = ColorFor(_tracked[a] && _tracked[b], _bad[a] && _bad[b]);
        color.a *= alpha;
        AddLine(vh, _local[a], _local[b], halfLine, color);
      }

      foreach (var j in JointDots)
      {
        var alpha = Alpha(j);
        if (alpha <= 0f)
        {
          continue;
        }
        var color = ColorFor(_tracked[j], _bad[j]);
        color.a *= alpha;
        AddDisc(vh, _local[j], radius, color);
      }
    }

    private Color ColorFor(bool tracked, bool bad)
    {
      if (!_assessing)
      {
        return _neutralColor;
      }
      if (bad)
      {
        return _badColor;
      }
      return tracked ? _goodColor : _neutralColor;
    }

    /// <summary>0 below the hide threshold, then fading from 35% up to full opacity at _fullAtVisibility.</summary>
    private float Alpha(int landmark)
    {
      var v = _frame.Visibility[landmark];
      if (v < _hideBelowVisibility)
      {
        return 0f;
      }
      var t = Mathf.Clamp01((v - _hideBelowVisibility) / Mathf.Max(0.01f, _fullAtVisibility - _hideBelowVisibility));
      return Mathf.Lerp(0.35f, 1f, t);
    }

    private Camera EventCamera()
    {
      var root = canvas.rootCanvas;
      return root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
    }

    /// <summary>How many of this graphic's local units make one screen pixel (handles canvas scaling and fit/crop).</summary>
    private float LocalUnitsPerScreenPixel()
    {
      if (canvas == null)
      {
        return 1f;
      }
      var cam = EventCamera();
      var p0 = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.TransformPoint(Vector3.zero));
      var p1 = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.TransformPoint(new Vector3(100f, 0f, 0f)));
      var pixels = Vector2.Distance(p0, p1);
      return pixels > 1e-3f ? 100f / pixels : 1f;
    }

    private static Vector2 ToLocal(UnityEngine.Rect rect, Vector3 normalized)
      => ImageCoordinate.ImageNormalizedToPoint(rect, normalized.x, normalized.y, 0f, RotationAngle.Rotation0, false);

    private static void AddLine(VertexHelper vh, Vector2 from, Vector2 to, float halfWidth, Color c)
    {
      var direction = to - from;
      if (direction.sqrMagnitude < 1e-6f)
      {
        return;
      }
      var normal = new Vector2(-direction.y, direction.x).normalized * halfWidth;
      var start = vh.currentVertCount;
      vh.AddVert(from - normal, c, Vector2.zero);
      vh.AddVert(from + normal, c, Vector2.zero);
      vh.AddVert(to + normal, c, Vector2.zero);
      vh.AddVert(to - normal, c, Vector2.zero);
      vh.AddTriangle(start, start + 1, start + 2);
      vh.AddTriangle(start, start + 2, start + 3);
    }

    private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color c)
    {
      var start = vh.currentVertCount;
      vh.AddVert(center, c, Vector2.zero);
      for (var i = 0; i <= CircleSegments; i++)
      {
        var angle = i * Mathf.PI * 2f / CircleSegments;
        vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, c, Vector2.zero);
        if (i > 0)
        {
          vh.AddTriangle(start, start + i, start + i + 1);
        }
      }
    }
  }
}
