using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>A modal confirm dialog over a scrim: title, message, cancel + confirm. Back (or tapping the scrim) cancels.</summary>
  public class Dialog : MonoBehaviour
  {
    private CanvasGroup _group;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _message;
    private Button _confirm;
    private Button _cancel;
    private Action _onConfirm;
    private Action _onCancel;

    public bool IsOpen => gameObject.activeSelf;

    public static Dialog Create(RectTransform overlayRoot)
    {
      var t = Theme.Current;
      var scrim = Ui.Box(overlayRoot, "Dialog", t.scrim, 0f, true);
      Ui.Fill(scrim.rectTransform);
      var dialog = scrim.gameObject.AddComponent<Dialog>();
      dialog._group = scrim.gameObject.AddComponent<CanvasGroup>();
      Ui.Tappable(scrim, () => dialog.Cancel()).GetComponent<PressFeedback>().enabled = false;

      var card = Ui.Card(scrim.transform, "Card", t.surfaceRaised, 24f, 16f);
      var crt = (RectTransform)card.transform;
      crt.anchorMin = new Vector2(0f, 0.5f);
      crt.anchorMax = new Vector2(1f, 0.5f);
      crt.pivot = new Vector2(0.5f, 0.5f);
      crt.offsetMin = new Vector2(t.Dp(24f), 0f);
      crt.offsetMax = new Vector2(-t.Dp(24f), 0f);
      card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
      // Swallow taps on the card: without a click handler of its own, a tap on the card's background
      // bubbles up to the scrim's Button and cancels the dialog.
      card.GetComponent<Image>().raycastTarget = true;
      card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

      dialog._title = Ui.Label(card.transform, "", TextStyle.Heading);
      dialog._message = Ui.Label(card.transform, "", TextStyle.Body, t.textMuted);
      Ui.Spacer(card.transform, 8f);
      var buttons = Ui.HStack(card.transform, "Buttons", 12f, 0f, 0f, TextAnchor.MiddleRight);
      buttons.childForceExpandWidth = true;
      dialog._cancel = Ui.Button(buttons.transform, "Cancel", ButtonKind.Secondary, () => dialog.Cancel());
      dialog._confirm = Ui.Button(buttons.transform, "OK", ButtonKind.Primary, () => dialog.Confirm());
      Ui.Size(dialog._cancel, -1f, 52f, 1f);
      Ui.Size(dialog._confirm, -1f, 52f, 1f);
      scrim.gameObject.SetActive(false);
      return dialog;
    }

    public void Show(string title, string message, string confirmLabel, ButtonKind confirmKind, Action onConfirm,
      string cancelLabel = "Cancel", Action onCancel = null)
    {
      _title.text = title;
      _message.text = message;
      Ui.SetActive(_message, !string.IsNullOrEmpty(message));
      Ui.SetButtonLabel(_confirm, confirmLabel);
      var (bg, fg) = Ui.ButtonColors(confirmKind);
      _confirm.GetComponent<Image>().color = bg;
      foreach (var g in _confirm.GetComponentsInChildren<Graphic>(true))
      {
        if (g.gameObject != _confirm.gameObject)
        {
          g.color = fg;
        }
      }
      Ui.SetButtonLabel(_cancel, cancelLabel);
      Ui.SetActive(_cancel, !string.IsNullOrEmpty(cancelLabel));
      _onConfirm = onConfirm;
      _onCancel = onCancel;
      gameObject.SetActive(true);
      transform.SetAsLastSibling();
      _group.alpha = 0f;
      UiAnimator.Fade(_group, 1f, Theme.Current.transitionSeconds);
      UiAnimator.Pop(transform.GetChild(0), 0.94f, Theme.Current.transitionSeconds);
    }

    public void Cancel()
    {
      var cancel = _onCancel;
      Close();
      cancel?.Invoke();
    }

    private void Confirm()
    {
      var confirm = _onConfirm;
      Close();
      confirm?.Invoke();
    }

    /// <summary>Closes without running either callback (the context it asked about is gone).</summary>
    public void Dismiss()
    {
      if (IsOpen)
      {
        Close();
      }
    }

    private void Close()
    {
      _onConfirm = null;
      _onCancel = null;
      gameObject.SetActive(false);
    }
  }
}
