using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>Scales a button down slightly while pressed: immediate touch feedback without a colour change.</summary>
  public class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
  {
    [SerializeField] private float _pressedScale = 0.96f;
    private Selectable _selectable;

    private void Awake() => _selectable = GetComponent<Selectable>();

    public void OnPointerDown(PointerEventData eventData)
    {
      if (_selectable == null || _selectable.IsInteractable())
      {
        transform.localScale = Vector3.one * _pressedScale;
      }
    }

    public void OnPointerUp(PointerEventData eventData) => transform.localScale = Vector3.one;

    public void OnPointerExit(PointerEventData eventData) => transform.localScale = Vector3.one;

    private void OnDisable() => transform.localScale = Vector3.one;
  }
}
