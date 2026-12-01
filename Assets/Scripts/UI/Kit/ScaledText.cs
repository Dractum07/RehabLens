using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   Keeps a TMP text at its type-scale size (sp → canvas units) times the global text scale,
  ///   so turning on "Larger text" resizes every label without rebuilding screens.
  /// </summary>
  [RequireComponent(typeof(TMP_Text))]
  public class ScaledText : MonoBehaviour
  {
    private static float _scale = 1f;
    private static readonly List<ScaledText> Live = new List<ScaledText>();

    [SerializeField] private float _sp = 16f;
    private TMP_Text _text;

    public static float Scale
    {
      get => _scale;
      set
      {
        if (Mathf.Approximately(_scale, value))
        {
          return;
        }
        _scale = value;
        for (var i = 0; i < Live.Count; i++)
        {
          Live[i].Apply();
        }
      }
    }

    public float Sp
    {
      get => _sp;
      set
      {
        _sp = value;
        Apply();
      }
    }

    private void Awake() => Apply();

    private void OnEnable()
    {
      Live.Add(this);
      Apply();
    }

    private void OnDisable() => Live.Remove(this);

    public void Apply()
    {
      if (_text == null)
      {
        _text = GetComponent<TMP_Text>();
      }
      var size = Theme.Current.Dp(_sp) * _scale;
      if (!Mathf.Approximately(_text.fontSize, size))
      {
        _text.fontSize = size;
        // Parents (chips, rows, cards) size to their text: refit them too.
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
      }
    }
  }
}
