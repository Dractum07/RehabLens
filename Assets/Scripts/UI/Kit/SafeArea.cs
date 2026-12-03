using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>Fits its RectTransform to Screen.safeArea (notches, rounded corners, gesture bar).</summary>
  [ExecuteAlways]
  public class SafeArea : MonoBehaviour
  {
    private Rect _applied;
    private Vector2Int _screen;

    private void OnEnable() => Apply();

    private void Update()
    {
      if (_applied != UnityEngine.Screen.safeArea || _screen.x != UnityEngine.Screen.width || _screen.y != UnityEngine.Screen.height)
      {
        Apply();
      }
    }

    public void Apply()
    {
      var area = UnityEngine.Screen.safeArea;
      var w = UnityEngine.Screen.width;
      var h = UnityEngine.Screen.height;
      _applied = area;
      _screen = new Vector2Int(w, h);
      var rt = (RectTransform)transform;
      if (w <= 0 || h <= 0 || area.width <= 0f || area.height <= 0f)
      {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
      }
      else
      {
        rt.anchorMin = new Vector2(area.xMin / w, area.yMin / h);
        rt.anchorMax = new Vector2(area.xMax / w, area.yMax / h);
      }
      rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
  }
}
