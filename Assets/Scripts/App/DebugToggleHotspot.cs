using UnityEngine;
using UnityEngine.EventSystems;

namespace RehabLens.App
{
  /// <summary>Hidden debug toggle: tap this element (the session title bar) 5 times within 2 seconds.</summary>
  public class DebugToggleHotspot : MonoBehaviour, IPointerClickHandler
  {
    [SerializeField] private DebugOverlay _overlay;
    [SerializeField] private int _taps = 5;
    [SerializeField] private float _windowSeconds = 2f;

    private int _count;
    private float _firstTapAt;

    public DebugOverlay Overlay
    {
      get => _overlay;
      set => _overlay = value;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
      var now = Time.unscaledTime;
      if (_count == 0 || now - _firstTapAt > _windowSeconds)
      {
        _count = 0;
        _firstTapAt = now;
      }
      if (++_count >= _taps)
      {
        _count = 0;
        if (_overlay != null)
        {
          _overlay.Toggle();
        }
      }
    }
  }
}
