using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>An on/off switch (track + knob) with an animated knob. The whole parent row is the touch target.</summary>
  public class SwitchControl : MonoBehaviour, IPointerClickHandler
  {
    [SerializeField] private Image _track;
    [SerializeField] private RectTransform _knob;
    private bool _on;
    private float _shown;

    public event Action<bool> Changed;

    public bool IsOn
    {
      get => _on;
      set => Set(value, false);
    }

    internal void Init(Image track, RectTransform knob)
    {
      _track = track;
      _knob = knob;
      Apply(true);
    }

    public void Set(bool on, bool notify)
    {
      if (_on == on)
      {
        return;
      }
      _on = on;
      if (!Application.isPlaying)
      {
        Apply(true);
      }
      if (notify)
      {
        Changed?.Invoke(on);
      }
    }

    public void Toggle() => Set(!_on, true);

    public void OnPointerClick(PointerEventData eventData) => Toggle();

    private void Update() => Apply(false);

    private void Apply(bool immediate)
    {
      var target = _on ? 1f : 0f;
      _shown = immediate ? target : Mathf.MoveTowards(_shown, target, Time.unscaledDeltaTime / 0.15f);
      if (_track == null || _knob == null)
      {
        return;
      }
      var t = Theme.Current;
      _track.color = Color.Lerp(t.surfaceRaised * 1.6f, t.primary, _shown);
      var travel = ((RectTransform)_track.transform).rect.width - _knob.rect.width - t.Dp(6f);
      var position = new Vector2(t.Dp(3f) + travel * _shown, 0f);
      // Runs every frame: only touch the RectTransform when the knob actually moves (it dirties the canvas).
      if (_knob.anchoredPosition != position)
      {
        _knob.anchoredPosition = position;
      }
    }
  }
}
