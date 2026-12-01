using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>A number that rolls to its new value (reps, seconds, percentages) and pops when it changes. Caches strings, so no per-frame allocation.</summary>
  [RequireComponent(typeof(TMP_Text))]
  public class AnimatedCounter : MonoBehaviour
  {
    private static readonly string[] Numbers = BuildNumbers();
    [SerializeField] private float _rollSeconds = 0.35f;
    private TMP_Text _text;
    private float _shown;
    private float _target;
    private int _rendered = int.MinValue;
    private string _suffix = "";

    public string Suffix
    {
      get => _suffix;
      set
      {
        _suffix = value ?? "";
        _rendered = int.MinValue;
      }
    }

    private void Awake() => _text = GetComponent<TMP_Text>();

    public void SetValue(float value, bool animate = true)
    {
      if (Mathf.Approximately(value, _target) && _rendered != int.MinValue)
      {
        return;
      }
      var increased = Mathf.FloorToInt(value) > Mathf.FloorToInt(_target);
      _target = value;
      if (!animate || !Application.isPlaying)
      {
        _shown = value;
      }
      if (increased && animate)
      {
        UiAnimator.Pop(transform);
      }
      Render();
    }

    private void Update()
    {
      if (Mathf.Approximately(_shown, _target))
      {
        return;
      }
      var speed = Mathf.Max(1f, Mathf.Abs(_target - _shown)) / Mathf.Max(0.05f, _rollSeconds);
      _shown = Mathf.MoveTowards(_shown, _target, speed * Time.unscaledDeltaTime);
      Render();
    }

    private void Render()
    {
      if (_text == null)
      {
        _text = GetComponent<TMP_Text>();
      }
      var whole = Mathf.FloorToInt(_shown + 0.0001f);
      if (whole == _rendered)
      {
        return;
      }
      _rendered = whole;
      var number = whole >= 0 && whole < Numbers.Length ? Numbers[whole] : whole.ToString(System.Globalization.CultureInfo.InvariantCulture);
      _text.text = _suffix.Length == 0 ? number : number + _suffix;
    }

    private static string[] BuildNumbers()
    {
      var numbers = new string[1000];
      for (var i = 0; i < numbers.Length; i++)
      {
        numbers[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
      }
      return numbers;
    }
  }
}
