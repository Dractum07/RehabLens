using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   Lays children out left to right at their preferred size and wraps to a new line when the
  ///   row is full (chip rows), so larger text or a narrow screen never squeezes chips together.
  /// </summary>
  public class FlowLayoutGroup : LayoutGroup
  {
    [SerializeField] private float _spacingX = 12f;
    [SerializeField] private float _spacingY = 12f;

    private float _height;

    public void SetSpacing(float x, float y)
    {
      _spacingX = x;
      _spacingY = y;
      SetDirty();
    }

    public override void CalculateLayoutInputHorizontal()
    {
      base.CalculateLayoutInputHorizontal();
      var widest = 0f;
      foreach (var child in rectChildren)
      {
        widest = Mathf.Max(widest, LayoutUtility.GetPreferredWidth(child));
      }
      SetLayoutInputForAxis(widest + padding.horizontal, widest + padding.horizontal, 1f, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
      _height = Arrange(false);
      SetLayoutInputForAxis(_height, _height, 0f, 1);
    }

    public override void SetLayoutHorizontal() => Arrange(true);

    public override void SetLayoutVertical() => Arrange(true);

    private float Arrange(bool apply)
    {
      var width = rectTransform.rect.width - padding.horizontal;
      var x = 0f;
      var y = (float)padding.top;
      var lineHeight = 0f;
      var line = new List<(RectTransform, float, float)>();
      void Flush()
      {
        foreach (var (child, cx, w) in line)
        {
          if (apply)
          {
            var h = LayoutUtility.GetPreferredHeight(child);
            SetChildAlongAxis(child, 0, padding.left + cx, w);
            SetChildAlongAxis(child, 1, y + (lineHeight - h) * 0.5f, h);
          }
        }
        line.Clear();
      }
      foreach (var child in rectChildren)
      {
        var w = Mathf.Min(LayoutUtility.GetPreferredWidth(child), Mathf.Max(1f, width));
        var h = LayoutUtility.GetPreferredHeight(child);
        if (x > 0f && x + w > width)
        {
          Flush();
          y += lineHeight + _spacingY;
          x = 0f;
          lineHeight = 0f;
        }
        line.Add((child, x, w));
        x += w + _spacingX;
        lineHeight = Mathf.Max(lineHeight, h);
      }
      Flush();
      return y + lineHeight + padding.bottom;
    }
  }
}
