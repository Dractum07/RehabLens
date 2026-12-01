using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabLens.UI
{
  /// <summary>
  ///   Brief message at the bottom of the screen with an optional action ("Undo"). One at a time;
  ///   a new message replaces the current one. Hides itself after a few seconds.
  /// </summary>
  public class Snackbar : MonoBehaviour
  {
    private CanvasGroup _group;
    private TextMeshProUGUI _text;
    private Button _action;
    private Action _onAction;
    private Action _onExpire;
    private float _hideAt = float.PositiveInfinity;
    private Coroutine _fade;

    public static Snackbar Create(RectTransform overlayRoot)
    {
      var t = Theme.Current;
      var card = Ui.Box(overlayRoot, "Snackbar", t.surfaceRaised, t.radiusSmall, true);
      var rt = card.rectTransform;
      rt.anchorMin = new Vector2(0f, 0f);
      rt.anchorMax = new Vector2(1f, 0f);
      rt.pivot = new Vector2(0.5f, 0f);
      rt.offsetMin = new Vector2(t.Dp(16f), t.Dp(24f));
      rt.offsetMax = new Vector2(-t.Dp(16f), t.Dp(24f));
      var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
      row.padding = Ui.Pad(16f, 8f);
      row.spacing = t.Dp(8f);
      row.childAlignment = TextAnchor.MiddleLeft;
      row.childControlWidth = true;
      row.childControlHeight = true;
      row.childForceExpandWidth = false;
      card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

      var bar = card.gameObject.AddComponent<Snackbar>();
      bar._group = card.gameObject.AddComponent<CanvasGroup>();
      bar._text = Ui.Label(card.transform, "", TextStyle.Body);
      Ui.Size(bar._text, -1f, -1f, 1f);
      bar._text.margin = new Vector4(0f, t.Dp(8f), 0f, t.Dp(8f));
      bar._action = Ui.Button(card.transform, "Undo", ButtonKind.Ghost, () => bar.OnAction(), Icon.None, 48f);
      Ui.Size(bar._action, 96f, 48f);
      card.gameObject.SetActive(false);
      return bar;
    }

    /// <param name="onExpire">Called when the message times out or is replaced without the action being taken.</param>
    public void Show(string message, string actionLabel = null, Action onAction = null, float seconds = 4f, Action onExpire = null)
    {
      // A replaced message counts as expired: its pending work (e.g. a delete) is committed.
      var previousExpire = _onExpire;
      _onExpire = null;
      previousExpire?.Invoke();

      _text.text = message;
      _onAction = onAction;
      _onExpire = onExpire;
      var hasAction = !string.IsNullOrEmpty(actionLabel) && onAction != null;
      Ui.SetActive(_action, hasAction);
      if (hasAction)
      {
        Ui.SetButtonLabel(_action, actionLabel);
      }
      gameObject.SetActive(true);
      transform.SetAsLastSibling();
      UiAnimator.Stop(_fade);
      _group.alpha = 0f;
      _fade = UiAnimator.Fade(_group, 1f, Theme.Current.transitionSeconds);
      _hideAt = Time.unscaledTime + seconds;
    }

    public void Dismiss(bool expired = true)
    {
      if (!gameObject.activeSelf)
      {
        return;
      }
      _hideAt = float.PositiveInfinity;
      var expire = expired ? _onExpire : null;
      _onExpire = null;
      _onAction = null;
      UiAnimator.Stop(_fade);
      _fade = UiAnimator.Fade(_group, 0f, Theme.Current.transitionSeconds, () => gameObject.SetActive(false));
      expire?.Invoke();
    }

    private void OnAction()
    {
      var action = _onAction;
      _onExpire = null;
      Dismiss(false);
      action?.Invoke();
    }

    private void Update()
    {
      if (Time.unscaledTime >= _hideAt)
      {
        Dismiss();
      }
    }

    private void OnApplicationPause(bool paused)
    {
      // Don't leave an undoable action hanging if the app is killed in the background.
      if (paused)
      {
        Dismiss();
      }
    }
  }
}
