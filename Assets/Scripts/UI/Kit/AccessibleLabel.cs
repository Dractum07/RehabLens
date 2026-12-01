using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>A label for things without visible text (icon buttons), used in logs/tests and ready for a screen reader.</summary>
  public class AccessibleLabel : MonoBehaviour
  {
    public string Label;
  }
}
