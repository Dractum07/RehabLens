using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   Bar per value (0-100), e.g. the form score of each rep, coloured good/so-so/poor by the theme,
  ///   with gridlines at 0/50/100 and a dashed target line (80%). Tapping a bar selects it
  ///   (<see cref="BarSelected" />); the selected bar is outlined. Axis labels are separate texts.
  /// </summary>
  [RequireComponent(typeof(CanvasRenderer))]
  public class BarChartGraphic : MaskableGraphic, IPointerClickHandler
  {
    [SerializeField, Range(0f, 0.8f)] private float _gap = 0.3f;
    [SerializeField] private float _target = 80f;

    private readonly List<float> _values = new List<float>();
    private int _selected = -1;

    public event Action<int> BarSelected;

    public int Selected
    {
      get => _selected;
      set
      {
        _selected = value;
        SetVerticesDirty();
      }
    }

    public float Target
    {
      get => _target;
      set
      {
        _target = value;
        SetVerticesDirty();
      }
    }

    public void SetValues(IEnumerable<float> values)
    {
      _values.Clear();
      if (values != null)
      {
        _values.AddRange(values);
      }
      _selected = -1;
      SetVerticesDirty();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
      if (_values.Count == 0 ||
          !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, eventData.pressEventCamera, out var local))
      {
        return;
      }
      var r = rectTransform.rect;
      var index = Mathf.Clamp(Mathf.FloorToInt((local.x - r.xMin) / (r.width / _values.Count)), 0, _values.Count - 1);
      Selected = index;
      BarSelected?.Invoke(index);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
      vh.Clear();
      var t = Theme.Current;
      var r = rectTransform.rect;
      var grid = Theme.WithAlpha(t.text, 0.12f);
      Quad(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin + 2f), Theme.WithAlpha(t.text, 0.35f));
      Quad(vh, new Vector2(r.xMin, r.center.y - 1f), new Vector2(r.xMax, r.center.y + 1f), grid);
      Quad(vh, new Vector2(r.xMin, r.yMax - 2f), new Vector2(r.xMax, r.yMax), grid);

      if (_values.Count > 0)
      {
        var slot = r.width / _values.Count;
        var barWidth = Mathf.Max(2f, slot * (1f - _gap));
        for (var i = 0; i < _values.Count; i++)
        {
          var v = Mathf.Clamp(_values[i], 0f, 100f);
          var x0 = r.xMin + i * slot + (slot - barWidth) * 0.5f;
          var height = Mathf.Max(6f, r.height * v / 100f);
          var c = t.ForForm(v);
          if (_selected >= 0 && i != _selected)
          {
            c = Theme.WithAlpha(c, 0.45f);
          }
          Quad(vh, new Vector2(x0, r.yMin), new Vector2(x0 + barWidth, r.yMin + height), c);
          if (i == _selected)
          {
            Quad(vh, new Vector2(x0, r.yMin + height + 6f), new Vector2(x0 + barWidth, r.yMin + height + 12f), t.text);
          }
        }
      }

      // Dashed target line over the bars.
      var y = r.yMin + r.height * Mathf.Clamp01(_target / 100f);
      var dash = Mathf.Max(8f, r.width / 60f);
      for (var x = r.xMin; x < r.xMax; x += dash * 2f)
      {
        Quad(vh, new Vector2(x, y - 1.5f), new Vector2(Mathf.Min(x + dash, r.xMax), y + 1.5f), Theme.WithAlpha(t.text, 0.6f));
      }
    }

    private static void Quad(VertexHelper vh, Vector2 min, Vector2 max, Color c)
    {
      var i = vh.currentVertCount;
      vh.AddVert(new Vector3(min.x, min.y), c, Vector2.zero);
      vh.AddVert(new Vector3(min.x, max.y), c, Vector2.zero);
      vh.AddVert(new Vector3(max.x, max.y), c, Vector2.zero);
      vh.AddVert(new Vector3(max.x, min.y), c, Vector2.zero);
      vh.AddTriangle(i, i + 1, i + 2);
      vh.AddTriangle(i, i + 2, i + 3);
    }
  }
}
