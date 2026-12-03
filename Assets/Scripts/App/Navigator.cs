using System;
using System.Collections.Generic;
using RehabLens.UI;
using UnityEngine;

namespace RehabLens.App
{
  public enum ScreenId { Onboarding, Home, Intro, Session, Summary, History, HistoryDetail, Settings, About }

  /// <summary>
  ///   Screen stack with Android back behaviour: Show pushes, Back pops (asking the screen first),
  ///   Reset clears to a root. Each change cross-fades the new screen in (200 ms, a short upward
  ///   slide) and hides the old one. Screens that let the camera show through (the session) are
  ///   marked transparent, and the opaque app background is hidden while one is on top.
  /// </summary>
  public sealed class Navigator
  {
    private readonly Dictionary<ScreenId, ScreenBase> _screens = new Dictionary<ScreenId, ScreenBase>();
    private readonly List<ScreenId> _stack = new List<ScreenId>();
    private readonly GameObject _background;
    private Coroutine _transition;

    public Navigator(GameObject background)
    {
      _background = background;
    }

    public event Action<ScreenId> Changed;

    public ScreenId? Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : (ScreenId?)null;

    public ScreenBase CurrentScreen => Current.HasValue ? _screens[Current.Value] : null;

    public int Depth => _stack.Count;

    public void Register(ScreenBase screen)
    {
      _screens[screen.Id] = screen;
      screen.gameObject.SetActive(false);
    }

    public T Get<T>(ScreenId id) where T : ScreenBase => (T)_screens[id];

    /// <summary>Pushes <paramref name="id" /> (if it's already on the stack, pops back to it).</summary>
    public void Show(ScreenId id)
    {
      var existing = _stack.IndexOf(id);
      if (existing >= 0)
      {
        PopTo(existing);
        return;
      }
      var from = CurrentScreen;
      _stack.Add(id);
      SwitchTo(from, _screens[id], forward: true);
    }

    /// <summary>Replaces the top screen (e.g. Session → Summary, so Back from the summary goes Home).</summary>
    public void Replace(ScreenId id)
    {
      var from = CurrentScreen;
      if (_stack.Count > 0)
      {
        _stack.RemoveAt(_stack.Count - 1);
      }
      _stack.Remove(id);
      _stack.Add(id);
      SwitchTo(from, _screens[id], forward: true);
    }

    /// <summary>Clears the stack to a single root screen.</summary>
    public void Reset(ScreenId root)
    {
      var from = CurrentScreen;
      _stack.Clear();
      _stack.Add(root);
      SwitchTo(from, _screens[root], forward: false);
    }

    /// <summary>Handles Android back. Returns false at the root (the app decides what to do).</summary>
    public bool Back()
    {
      var screen = CurrentScreen;
      if (screen != null && screen.HandleBack())
      {
        return true;
      }
      if (_stack.Count <= 1)
      {
        return false;
      }
      PopTo(_stack.Count - 2);
      return true;
    }

    private void PopTo(int index)
    {
      var from = CurrentScreen;
      _stack.RemoveRange(index + 1, _stack.Count - index - 1);
      SwitchTo(from, CurrentScreen, forward: false);
    }

    private void SwitchTo(ScreenBase from, ScreenBase to, bool forward)
    {
      if (from == to)
      {
        to.OnShow();
        return;
      }
      UiAnimator.Stop(_transition);
      if (from != null)
      {
        from.OnHide();
        from.gameObject.SetActive(false);
      }
      _background.SetActive(!to.Transparent);
      to.gameObject.SetActive(true);
      to.transform.SetAsLastSibling();
      to.OnShow();

      var group = to.Group;
      var rt = (RectTransform)to.transform;
      var slide = Theme.Current.Dp(forward ? 24f : -12f);
      group.alpha = 0f;
      group.interactable = false;
      _transition = UiAnimator.Run(Theme.Current.transitionSeconds, t =>
      {
        group.alpha = t;
        rt.anchoredPosition = new Vector2(0f, -slide * (1f - t));
      }, () =>
      {
        group.alpha = 1f;
        group.interactable = true;
        rt.anchoredPosition = Vector2.zero;
      });
      Changed?.Invoke(to.Id);
    }
  }
}
