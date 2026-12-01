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
  ///   Tiny tween runner for 150-250 ms UI transitions (fades, slides, pops), on unscaled time. In
  ///   edit mode (snapshot renders) and with reduced motion, the end state is applied at once.
  /// </summary>
  public class UiAnimator : MonoBehaviour
  {
    private static UiAnimator _instance;

    /// <summary>Skip animations (accessibility setting).</summary>
    public static bool ReduceMotion { get; set; }

    private static UiAnimator Instance
    {
      get
      {
        if (_instance == null)
        {
          var go = new GameObject("UiAnimator") { hideFlags = HideFlags.HideAndDontSave };
          DontDestroyOnLoad(go);
          _instance = go.AddComponent<UiAnimator>();
        }
        return _instance;
      }
    }

    private static bool Instant => !Application.isPlaying || ReduceMotion;

    /// <summary>Animates <paramref name="apply" /> from 0 to 1 over <paramref name="seconds" /> with ease-out. Returns a handle to stop it.</summary>
    public static Coroutine Run(float seconds, Action<float> apply, Action done = null)
    {
      if (Instant || seconds <= 0f)
      {
        apply(1f);
        done?.Invoke();
        return null;
      }
      return Instance.StartCoroutine(Routine(seconds, apply, done));
    }

    public static void Stop(Coroutine routine)
    {
      if (routine != null && _instance != null)
      {
        _instance.StopCoroutine(routine);
      }
    }

    public static Coroutine Fade(CanvasGroup group, float to, float seconds, Action done = null)
    {
      var from = group.alpha;
      return Run(seconds, t => group.alpha = Mathf.Lerp(from, to, t), done);
    }

    /// <summary>Scales from <paramref name="from" /> to 1 with a slight overshoot (counter ticks, badges).</summary>
    public static Coroutine Pop(Transform target, float from = 0.85f, float seconds = 0.22f)
    {
      return Run(seconds, t =>
      {
        var s = t < 0.7f ? Mathf.Lerp(from, 1.06f, t / 0.7f) : Mathf.Lerp(1.06f, 1f, (t - 0.7f) / 0.3f);
        if (target != null)
        {
          target.localScale = Vector3.one * s;
        }
      });
    }

    private static IEnumerator Routine(float seconds, Action<float> apply, Action done)
    {
      var start = Time.unscaledTime;
      while (true)
      {
        var t = Mathf.Clamp01((Time.unscaledTime - start) / seconds);
        var eased = 1f - (1f - t) * (1f - t) * (1f - t);
        apply(eased);
        if (t >= 1f)
        {
          break;
        }
        yield return null;
      }
      done?.Invoke();
    }
  }
}
